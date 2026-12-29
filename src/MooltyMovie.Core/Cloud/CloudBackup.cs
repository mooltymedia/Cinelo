using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using MooltyMovie.Core.Data;
using MooltyMovie.Core.Data.Migrations;
using MooltyMovie.Core.Sync;

namespace MooltyMovie.Core.Cloud;

public sealed class CloudBackup : IDisposable
{
    public const int Capacity = 1_000_000;

    private const string KeyPrefix = "backup.";

    private const string ForgetPlayersRankingSql = "UPDATE players_state SET ranking = NULL, ranking_tag = NULL, ranking_read_at = 0;";

    private const string ForgetLinkSql = $"PRAGMA secure_delete = ON; {SyncStore.ForgetLinkSql} UPDATE sync_state SET device_location = '';";

    private readonly ICloudStore _store;
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IDatabaseMigrator _migrator;
    private readonly string _installationId;
    private readonly string _workDirectory;
    private readonly string _backupsDirectory;
    private readonly TimeProvider _timeProvider;
    private readonly bool _keepsLink;
    private readonly int _capacity;
    private readonly ICloudBackupState _state;
    private readonly IBackupKeyring? _keyring;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public CloudBackup(
        ICloudStore store,
        ISqliteConnectionFactory connectionFactory,
        IDatabaseMigrator migrator,
        string installationId,
        string workDirectory,
        string backupsDirectory,
        TimeProvider timeProvider,
        bool keepsLink = true,
        int capacity = Capacity,
        ICloudBackupState? state = null,
        IBackupKeyring? keyring = null)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
        _connectionFactory = connectionFactory;
        _migrator = migrator;
        _installationId = installationId;
        _workDirectory = workDirectory;
        _backupsDirectory = backupsDirectory;
        _timeProvider = timeProvider;
        _keepsLink = keepsLink;
        _capacity = capacity;
        _state = state ?? new CloudBackupState();
        _keyring = keyring;
        store.Changed += OnStoreChanged;
    }

    private string OwnKey => KeyPrefix + _installationId;

    public bool IsPaused => _state.IsBackupPaused;

    public bool IsFull => _state.IsBackupRefused;

    public bool HasCopies => _store.IsSupported && FindKeys().Count > 0;

    public CloudBackupInfo? FindOwn() => _store.IsSupported ? CloudBackupFile.ReadInfo(Open(_store.Read(OwnKey))) : null;

    public CloudBackupEntry? FindOther() => FindOthers().FirstOrDefault(entry => entry.Info.SchemaVersion <= _migrator.LatestVersion);

    public bool HasLockedCopy() => _store.IsSupported && FindOtherKeys().Exists(key => IsLocked(_store.Read(key)));

    public bool Contains(CloudBackupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return _store.IsSupported && _store.Read(entry.Key) is not null;
    }

    public async Task<int> CountDuelsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await CountAsync(connection, "SELECT COUNT(*) FROM duels", cancellationToken);
    }

    public async Task<CloudBackupSaveResult> SaveAsync(CancellationToken cancellationToken = default)
    {
        if (!_store.IsSupported)
        {
            return CloudBackupSaveResult.Unsupported;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (IsPaused)
            {
                return CloudBackupSaveResult.Paused;
            }

            int profileCount;
            int duelCount;
            int schemaVersion;
            var path = GetWorkPath();
            byte[] database;
            try
            {
                await using (var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken))
                {
                    if (await CountAsync(connection, "SELECT COUNT(*) FROM duels", cancellationToken) == 0
                        && await CountAsync(connection, "SELECT COUNT(*) FROM profile_movies WHERE exclusion_reason IS NOT NULL", cancellationToken) == 0
                        && await CountAsync(connection, "SELECT COUNT(*) FROM profiles", cancellationToken) < 2)
                    {
                        return CloudBackupSaveResult.NothingToSave;
                    }

                    await connection.ExecuteAsync(new CommandDefinition("VACUUM INTO @path", new { path }, cancellationToken: cancellationToken));
                }

                await using (var snapshot = await OpenFileAsync(path, cancellationToken))
                {
                    await snapshot.ExecuteAsync(new CommandDefinition(ForgetPlayersRankingSql, cancellationToken: cancellationToken));
                    if (!_keepsLink)
                    {
                        await snapshot.ExecuteAsync(new CommandDefinition(ForgetLinkSql, cancellationToken: cancellationToken));
                    }

                    profileCount = await CountAsync(snapshot, "SELECT COUNT(*) FROM profiles", cancellationToken);
                    duelCount = await CountAsync(snapshot, "SELECT COUNT(*) FROM duels", cancellationToken);
                    schemaVersion = await CountAsync(snapshot, "PRAGMA user_version", cancellationToken);
                }

                database = await File.ReadAllBytesAsync(path, cancellationToken);
            }
            finally
            {
                File.Delete(path);
            }

            var fingerprint = Convert.ToHexString(SHA256.HashData(database));
            if (!_state.IsBackupRefused
                && CloudBackupSeal.IsSealed(_store.Read(OwnKey)) == _keyring is not null
                && FindOwn()?.Fingerprint == fingerprint)
            {
                ProtectOldCopies();
                return CloudBackupSaveResult.Unchanged;
            }

            var packed = CloudBackupFile.Pack(
                new CloudBackupInfo(_timeProvider.GetUtcNow(), schemaVersion, profileCount, duelCount, fingerprint),
                database);
            if (packed.Length + (_keyring is null ? 0 : CloudBackupSeal.Overhead) > _capacity)
            {
                _state.IsBackupRefused = true;
                return CloudBackupSaveResult.TooLarge;
            }

            var content = Protect(packed);
            MakeRoom(content.Length);
            _state.IsBackupRefused = false;
            _store.Write(OwnKey, content);
            ProtectOldCopies();
            return CloudBackupSaveResult.Saved;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RestoreAsync(CloudBackupEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var content = Open(_store.Read(entry.Key)) ?? throw new InvalidDataException("The backup is no longer available.");
            var path = GetWorkPath();
            try
            {
                await using (var file = File.Create(path))
                {
                    CloudBackupFile.Unpack(content, file);
                }

                await using var source = await OpenFileAsync(path, cancellationToken);
                await EnsureIsUsableAsync(source, cancellationToken);

                await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
                await KeepCurrentAsync(connection, cancellationToken);
                source.BackupDatabase(connection);
            }
            finally
            {
                File.Delete(path);
            }

            await _migrator.MigrateAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }

        try
        {
            if (await SaveAsync(cancellationToken) is CloudBackupSaveResult.Saved or CloudBackupSaveResult.Unchanged)
            {
                _store.Remove(entry.Key);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Trace.TraceError(exception.ToString());
        }
    }

    public async Task EraseAsync(CancellationToken cancellationToken = default)
    {
        _state.IsBackupPaused = true;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var key in _store.IsSupported ? FindKeys() : [])
            {
                _store.Remove(key);
            }

            _state.IsBackupRefused = false;
            _keyring?.Clear();
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<CloudBackupSaveResult> ResumeAsync(CancellationToken cancellationToken = default)
    {
        _state.IsBackupPaused = false;
        return SaveAsync(cancellationToken);
    }

    public void Dispose()
    {
        _store.Changed -= OnStoreChanged;
        _gate.Dispose();
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        try
        {
            if (_store.IsFull)
            {
                _state.IsBackupRefused = true;
            }
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
        }
    }

    private List<string> FindKeys() => [.. _store.Keys.Where(key => key.StartsWith(KeyPrefix, StringComparison.Ordinal))];

    private List<string> FindOtherKeys() => FindKeys().FindAll(key => key != OwnKey);

    private byte[]? Open(byte[]? content)
    {
        if (content is null || !CloudBackupSeal.IsSealed(content))
        {
            return content;
        }

        return _keyring?.Read(CloudBackupSeal.ReadKeyId(content)) is { } key ? CloudBackupSeal.Open(content, key) : null;
    }

    private bool IsLocked(byte[]? content)
    {
        if (content is null || !CloudBackupSeal.IsSealed(content))
        {
            return false;
        }

        try
        {
            return _keyring?.Read(CloudBackupSeal.ReadKeyId(content)) is null;
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            return true;
        }
    }

    private byte[] Protect(byte[] content)
    {
        if (_keyring is null)
        {
            return content;
        }

        var own = _store.Read(OwnKey);
        if (own is not null && CloudBackupSeal.IsSealed(own))
        {
            var ownId = CloudBackupSeal.ReadKeyId(own);
            if (_keyring.Read(ownId) is { } ownKey && CloudBackupSeal.Open(own, ownKey) is not null)
            {
                return CloudBackupSeal.Seal(content, ownId, ownKey);
            }
        }

        var id = CloudBackupSeal.CreateKeyId();
        var key = CloudBackupSeal.CreateKey();
        _keyring.Write(id, key);
        if (_keyring.Read(id) is not { } saved || !saved.AsSpan().SequenceEqual(key))
        {
            throw new InvalidOperationException("The backup key was not kept.");
        }

        return CloudBackupSeal.Seal(content, id, key);
    }

    private void ProtectOldCopies()
    {
        if (_keyring is null || _store.Read(OwnKey) is not { } own || !CloudBackupSeal.IsSealed(own))
        {
            return;
        }

        var id = CloudBackupSeal.ReadKeyId(own);
        foreach (var key in FindOtherKeys())
        {
            if (_store.Read(key) is { } content && CloudBackupFile.ReadInfo(content) is not null && _keyring.Read(id) is { } secret)
            {
                _store.Write(key, CloudBackupSeal.Seal(content, id, secret));
            }
        }
    }

    private List<CloudBackupEntry> FindOthers() => _store.IsSupported
        ? [.. FindOtherKeys()
            .Select(key => (Key: key, Info: CloudBackupFile.ReadInfo(Open(_store.Read(key)))))
            .Where(entry => entry.Info is not null)
            .Select(entry => new CloudBackupEntry(entry.Key, entry.Info!))
            .OrderByDescending(entry => entry.Info.SavedAt)]
        : [];

    private void MakeRoom(int length)
    {
        var used = length;
        List<string> readable = [.. FindOthers().Select(entry => entry.Key)];
        foreach (var key in FindOtherKeys().Except(readable).Concat(readable))
        {
            used += _store.Read(key)?.Length ?? 0;
            if (used > _capacity)
            {
                _store.Remove(key);
            }
        }
    }

    private async Task KeepCurrentAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        if (await CountAsync(connection, "SELECT COUNT(*) FROM duels", cancellationToken) == 0)
        {
            return;
        }

        Directory.CreateDirectory(_backupsDirectory);
        var timestamp = _timeProvider.GetLocalNow().ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        var path = Path.Combine(_backupsDirectory, $"mooltymovie-before-restore-{timestamp}.db");
        File.Delete(path);
        await connection.ExecuteAsync(new CommandDefinition("VACUUM INTO @path", new { path }, cancellationToken: cancellationToken));
    }

    private async Task EnsureIsUsableAsync(SqliteConnection source, CancellationToken cancellationToken)
    {
        var check = await source.ExecuteScalarAsync<string>(new CommandDefinition("PRAGMA quick_check", cancellationToken: cancellationToken));
        if (check != "ok")
        {
            throw new InvalidDataException("The backup is damaged.");
        }

        var version = await CountAsync(source, "PRAGMA user_version", cancellationToken);
        if (version == 0 || version > _migrator.LatestVersion)
        {
            throw new InvalidDataException("The backup comes from another version of MooltyMovie.");
        }
    }

    private string GetWorkPath()
    {
        Directory.CreateDirectory(_workDirectory);
        return Path.Combine(_workDirectory, $"cloud-{Guid.NewGuid():N}.db");
    }

    private static async Task<SqliteConnection> OpenFileAsync(string path, CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static Task<int> CountAsync(SqliteConnection connection, string sql, CancellationToken cancellationToken) =>
        connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, cancellationToken: cancellationToken));
}

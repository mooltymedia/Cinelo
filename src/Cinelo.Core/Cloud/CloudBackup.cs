using System.Globalization;
using System.Security.Cryptography;
using Cinelo.Core.Data;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Sync;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Cinelo.Core.Cloud;

public sealed class CloudBackup(
    ICloudStore store,
    ISqliteConnectionFactory connectionFactory,
    IDatabaseMigrator migrator,
    string installationId,
    string workDirectory,
    string backupsDirectory,
    TimeProvider timeProvider,
    bool keepsLink = true,
    int capacity = CloudBackup.Capacity) : IDisposable
{
    public const int Capacity = 1_000_000;

    private const string KeyPrefix = "backup.";

    private const string ForgetLinkSql = $"PRAGMA secure_delete = ON; {SyncStore.ForgetLinkSql} UPDATE sync_state SET device_location = '';";

    private readonly SemaphoreSlim _gate = new(1, 1);

    private string OwnKey => KeyPrefix + installationId;

    public CloudBackupInfo? FindOwn() => store.IsSupported ? CloudBackupFile.ReadInfo(store.Read(OwnKey)) : null;

    public CloudBackupEntry? FindOther() => FindOthers().FirstOrDefault(entry => entry.Info.SchemaVersion <= migrator.LatestVersion);

    public async Task<int> CountDuelsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await CountAsync(connection, "SELECT COUNT(*) FROM duels", cancellationToken);
    }

    public async Task<CloudBackupSaveResult> SaveAsync(CancellationToken cancellationToken = default)
    {
        if (!store.IsSupported)
        {
            return CloudBackupSaveResult.Unsupported;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            int profileCount;
            int duelCount;
            int schemaVersion;
            var path = GetWorkPath();
            byte[] database;
            try
            {
                await using (var connection = await connectionFactory.OpenConnectionAsync(cancellationToken))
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
                    if (!keepsLink)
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
            if (FindOwn()?.Fingerprint == fingerprint)
            {
                return CloudBackupSaveResult.Unchanged;
            }

            var content = CloudBackupFile.Pack(
                new CloudBackupInfo(timeProvider.GetUtcNow(), schemaVersion, profileCount, duelCount, fingerprint),
                database);
            if (content.Length > capacity)
            {
                return CloudBackupSaveResult.TooLarge;
            }

            MakeRoom(content.Length);
            store.Write(OwnKey, content);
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
            var content = store.Read(entry.Key) ?? throw new InvalidDataException("The backup is no longer available.");
            var path = GetWorkPath();
            try
            {
                await using (var file = File.Create(path))
                {
                    CloudBackupFile.Unpack(content, file);
                }

                await using var source = await OpenFileAsync(path, cancellationToken);
                await EnsureIsUsableAsync(source, cancellationToken);

                await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
                await KeepCurrentAsync(connection, cancellationToken);
                source.BackupDatabase(connection);
            }
            finally
            {
                File.Delete(path);
            }

            await migrator.MigrateAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }

        if (await SaveAsync(cancellationToken) is CloudBackupSaveResult.Saved or CloudBackupSaveResult.Unchanged)
        {
            store.Remove(entry.Key);
        }
    }

    public void Dispose() => _gate.Dispose();

    private List<CloudBackupEntry> FindOthers() => store.IsSupported
        ? [.. store.Keys
            .Where(key => key.StartsWith(KeyPrefix, StringComparison.Ordinal) && key != OwnKey)
            .Select(key => (Key: key, Info: CloudBackupFile.ReadInfo(store.Read(key))))
            .Where(entry => entry.Info is not null)
            .Select(entry => new CloudBackupEntry(entry.Key, entry.Info!))
            .OrderByDescending(entry => entry.Info.SavedAt)]
        : [];

    private void MakeRoom(int length)
    {
        var used = length;
        foreach (var other in FindOthers())
        {
            used += store.Read(other.Key)?.Length ?? 0;
            if (used > capacity)
            {
                store.Remove(other.Key);
            }
        }
    }

    private async Task KeepCurrentAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        if (await CountAsync(connection, "SELECT COUNT(*) FROM duels", cancellationToken) == 0)
        {
            return;
        }

        Directory.CreateDirectory(backupsDirectory);
        var timestamp = timeProvider.GetLocalNow().ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        var path = Path.Combine(backupsDirectory, $"cinelo-before-restore-{timestamp}.db");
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
        if (version == 0 || version > migrator.LatestVersion)
        {
            throw new InvalidDataException("The backup comes from another version of Cinelo.");
        }
    }

    private string GetWorkPath()
    {
        Directory.CreateDirectory(workDirectory);
        return Path.Combine(workDirectory, $"cloud-{Guid.NewGuid():N}.db");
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

using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace MooltyMovie.Server;

public sealed record StoredChange(long Seq, byte[] Payload);

public sealed record ChangePage(IReadOnlyList<StoredChange> Changes, long Cursor, bool HasMore);

public sealed record InviteState(byte[]? GuestKey);

public sealed record AnswerState(bool Exists, byte[]? Answer);

public sealed class ServerStore
{
    public const string DatabaseFileName = "mooltymovie-server.db";

    private readonly string _connectionString;

    public ServerStore(IOptions<ServerOptions> options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        var directory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.DataDirectory));
        Directory.CreateDirectory(directory);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, DatabaseFileName),
            ForeignKeys = true,
        }.ToString();
    }

    public void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        connection.Execute(
            """
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS groups (
                id TEXT PRIMARY KEY,
                access_hash TEXT NOT NULL,
                size_bytes INTEGER NOT NULL DEFAULT 0,
                created_at INTEGER NOT NULL
            ) STRICT;

            CREATE TABLE IF NOT EXISTS changes (
                seq INTEGER PRIMARY KEY AUTOINCREMENT,
                group_id TEXT NOT NULL REFERENCES groups (id) ON DELETE CASCADE,
                device_id TEXT NOT NULL,
                payload BLOB NOT NULL,
                created_at INTEGER NOT NULL
            ) STRICT;

            CREATE INDEX IF NOT EXISTS ix_changes_group_id_seq ON changes (group_id, seq);

            CREATE TABLE IF NOT EXISTS invites (
                code_hash TEXT PRIMARY KEY,
                group_id TEXT NOT NULL REFERENCES groups (id) ON DELETE CASCADE,
                host_key BLOB NOT NULL,
                guest_key BLOB,
                answer BLOB,
                expires_at INTEGER NOT NULL
            ) STRICT;
            """);
    }

    public async Task<bool> CreateGroupAsync(string groupId, string accessHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.ExecuteAsync(new CommandDefinition(
            "INSERT OR IGNORE INTO groups (id, access_hash, created_at) VALUES (@Id, @AccessHash, @Now);",
            new { Id = groupId, AccessHash = accessHash, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken)) > 0;
    }

    public async Task<string?> FindAccessHashAsync(string groupId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT access_hash FROM groups WHERE id = @Id;", new { Id = groupId }, cancellationToken: cancellationToken));
    }

    public async Task DeleteGroupAsync(string groupId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM groups WHERE id = @Id;", new { Id = groupId }, cancellationToken: cancellationToken));
    }

    public async Task<long?> AppendChangesAsync(
        string groupId,
        string deviceId,
        IReadOnlyList<byte[]> payloads,
        long maxGroupBytes,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payloads);

        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var hasRoom = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE groups SET size_bytes = size_bytes + @Size WHERE id = @GroupId AND size_bytes + @Size <= @MaxGroupBytes;",
            new { GroupId = groupId, Size = payloads.Sum(payload => (long)payload.Length), MaxGroupBytes = maxGroupBytes },
            transaction,
            cancellationToken: cancellationToken)) > 0;
        if (!hasRoom)
        {
            return null;
        }

        foreach (var payload in payloads)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO changes (group_id, device_id, payload, created_at) VALUES (@GroupId, @DeviceId, @Payload, @Now);",
                new { GroupId = groupId, DeviceId = deviceId, Payload = payload, Now = now.ToUnixTimeSeconds() },
                transaction,
                cancellationToken: cancellationToken));
        }

        var cursor = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COALESCE(MAX(seq), 0) FROM changes WHERE group_id = @GroupId;",
            new { GroupId = groupId },
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return cursor;
    }

    public async Task<ChangePage> ReadChangesAsync(string groupId, long after, string? exceptDevice, int limit, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        var rows = (await connection.QueryAsync<ChangeRow>(new CommandDefinition(
            """
            SELECT seq AS Seq, device_id AS DeviceId, payload AS Payload
            FROM changes
            WHERE group_id = @GroupId AND seq > @After
            ORDER BY seq
            LIMIT @Limit;
            """,
            new { GroupId = groupId, After = after, Limit = limit },
            cancellationToken: cancellationToken))).ToList();

        return new ChangePage(
            [.. rows.Where(row => row.DeviceId != exceptDevice).Select(row => new StoredChange(row.Seq, row.Payload))],
            rows.Count == 0 ? after : rows[^1].Seq,
            rows.Count == limit);
    }

    public async Task<bool> CreateInviteAsync(
        string codeHash,
        string groupId,
        byte[] hostKey,
        DateTimeOffset expiresAt,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            DELETE FROM invites WHERE expires_at <= @Now;

            INSERT OR IGNORE INTO invites (code_hash, group_id, host_key, expires_at)
            VALUES (@CodeHash, @GroupId, @HostKey, @ExpiresAt);
            """,
            new
            {
                CodeHash = codeHash,
                GroupId = groupId,
                HostKey = hostKey,
                ExpiresAt = expiresAt.ToUnixTimeSeconds(),
                Now = now.ToUnixTimeSeconds(),
            },
            cancellationToken: cancellationToken));

        return await FindInviteAsync(codeHash, groupId, now, cancellationToken) is not null;
    }

    public async Task DeleteExpiredInvitesAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM invites WHERE expires_at <= @Now;", new { Now = now.ToUnixTimeSeconds() }, cancellationToken: cancellationToken));
    }

    public async Task<InviteState?> FindInviteAsync(string codeHash, string groupId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<InviteRow>(new CommandDefinition(
            """
            SELECT 1 AS Found, guest_key AS GuestKey
            FROM invites
            WHERE code_hash = @CodeHash AND group_id = @GroupId AND expires_at > @Now;
            """,
            new { CodeHash = codeHash, GroupId = groupId, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken));

        return row is null ? null : new InviteState(row.GuestKey);
    }

    public async Task<byte[]?> JoinInviteAsync(string codeHash, byte[] guestKey, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<byte[]>(new CommandDefinition(
            """
            UPDATE invites SET guest_key = @GuestKey
            WHERE code_hash = @CodeHash AND guest_key IS NULL AND expires_at > @Now
            RETURNING host_key;
            """,
            new { CodeHash = codeHash, GuestKey = guestKey, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken));
    }

    public async Task<bool> AnswerInviteAsync(string codeHash, string groupId, byte[] answer, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE invites SET answer = @Answer
            WHERE code_hash = @CodeHash AND group_id = @GroupId
              AND guest_key IS NOT NULL AND answer IS NULL AND expires_at > @Now;
            """,
            new { CodeHash = codeHash, GroupId = groupId, Answer = answer, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken)) > 0;
    }

    public async Task<AnswerState> TakeAnswerAsync(string codeHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<InviteRow>(new CommandDefinition(
            """
            SELECT 1 AS Found, answer AS Answer
            FROM invites
            WHERE code_hash = @CodeHash AND guest_key IS NOT NULL AND expires_at > @Now;
            """,
            new { CodeHash = codeHash, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken));

        if (row is null)
        {
            return new AnswerState(false, null);
        }

        if (row.Answer is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM invites WHERE code_hash = @CodeHash;", new { CodeHash = codeHash }, cancellationToken: cancellationToken));
        }

        return new AnswerState(true, row.Answer);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private sealed class ChangeRow
    {
        public long Seq { get; set; }

        public string DeviceId { get; set; } = string.Empty;

        public byte[] Payload { get; set; } = [];
    }

    private sealed class InviteRow
    {
        public long Found { get; set; }

        public byte[]? GuestKey { get; set; }

        public byte[]? Answer { get; set; }
    }
}

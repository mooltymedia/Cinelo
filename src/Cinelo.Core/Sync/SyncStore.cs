using System.Data.Common;
using Cinelo.Core.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Cinelo.Core.Sync;

public sealed class SyncStore(ISqliteConnectionFactory connectionFactory, TimeProvider timeProvider) : ISyncStore
{
    public const string BackupLabel = "avant-liaison";

    internal const string ForgetLinkSql =
        """
        UPDATE sync_state
        SET group_id = NULL, group_key = NULL, cursor = 0, cursor_proof = NULL, is_tracking = 0, last_synced_at = NULL;
        DELETE FROM sync_outbox;
        DELETE FROM sync_deferred;
        """;

    private const string FollowSharedProfileSql =
        """
        UPDATE profiles
        SET sync_id = @SharedProfileId, reset_position = 0, updated_at = '1970-01-01T00:00:00Z'
        WHERE id = @ProfileId;
        """;

    private const string SelectMoviesSql =
        """
        SELECT 'movie' AS entity, m.sync_id AS id, m.title, m.original_title, m.release_year, m.runtime_minutes, m.director, m.genres,
               CASE WHEN m.catalog_id NOT LIKE 'import:%' THEN m.catalog_id END AS catalog_id,
               m.catalog_themes, m.tmdb_id, CASE WHEN m.is_adult = 0 THEN m.tmdb_poster_path END AS tmdb_poster_path, m.is_adult, m.for_children, m.for_children_updated_at AS updated_at,
               m.in_library, m.in_library_updated_at AS library_updated_at
        FROM movies m
        """;

    internal const string ReadMoviesSql =
        SelectMoviesSql +
        """

        WHERE m.for_children_updated_at IS NOT NULL
           OR m.in_library_updated_at IS NOT NULL
           OR m.id IN (SELECT left_movie_id FROM duels UNION SELECT right_movie_id FROM duels)
           OR m.id IN (SELECT movie_id FROM profile_movies WHERE exclusion_reason IS NOT NULL OR exclusion_updated_at IS NOT NULL)
        ORDER BY m.id;
        """;

    private const string SelectProfilesSql =
        """
        SELECT 'profile' AS entity, sync_id AS id, name, kind, source, reset_position, updated_at, NULL AS is_deleted FROM profiles
        UNION ALL
        SELECT 'profile', sync_id, NULL, NULL, NULL, NULL, NULL, 1 FROM deleted_profiles
        """;

    internal const string ReadProfilesSql =
        SelectProfilesSql +
        """

        ORDER BY id;
        """;

    private const string SelectDuelsSql =
        """
        SELECT 'duel' AS entity, d.sync_id AS id, p.sync_id AS profile_id,
               l.sync_id AS left_movie_id, r.sync_id AS right_movie_id, w.sync_id AS winner_movie_id,
               d.position, d.created_at,
               COALESCE(d.recorded_left_elo_before, d.left_elo_before) AS left_elo_before,
               COALESCE(d.recorded_right_elo_before, d.right_elo_before) AS right_elo_before,
               COALESCE(d.recorded_left_elo_after, d.left_elo_after) AS left_elo_after,
               COALESCE(d.recorded_right_elo_after, d.right_elo_after) AS right_elo_after
        FROM duels d
        JOIN profiles p ON p.id = d.profile_id
        JOIN movies l ON l.id = d.left_movie_id
        JOIN movies r ON r.id = d.right_movie_id
        LEFT JOIN movies w ON w.id = d.winner_movie_id
        """;

    private const string ReadDuelsSql =
        SelectDuelsSql +
        """

        ORDER BY d.profile_id, d.position, d.sync_id;
        """;

    private const string SelectCancelledDuelsSql =
        """
        SELECT 'duel' AS entity, c.sync_id AS id, p.sync_id AS profile_id, 1 AS is_deleted
        FROM cancelled_duels c JOIN profiles p ON p.id = c.profile_id
        """;

    internal const string ReadCancelledDuelsSql =
        SelectCancelledDuelsSql +
        """

        ORDER BY c.sync_id;
        """;

    private const string SelectExclusionsSql =
        """
        SELECT 'exclusion' AS entity, p.sync_id || ':' || m.sync_id AS id, p.sync_id AS profile_id, m.sync_id AS movie_id,
               e.exclusion_reason, COALESCE(e.exclusion_updated_at, e.updated_at) AS updated_at
        FROM profile_movies e
        JOIN profiles p ON p.id = e.profile_id
        JOIN movies m ON m.id = e.movie_id
        """;

    private const string ReadExclusionsSql =
        SelectExclusionsSql +
        """

        WHERE e.exclusion_reason IS NOT NULL OR e.exclusion_updated_at IS NOT NULL
        ORDER BY e.profile_id, e.movie_id;
        """;

    private const string EnqueueEverythingSql =
        """
        DELETE FROM sync_outbox;
        UPDATE movies
        SET is_shared = for_children_updated_at IS NOT NULL
            OR in_library_updated_at IS NOT NULL
            OR id IN (SELECT left_movie_id FROM duels UNION SELECT right_movie_id FROM duels)
            OR id IN (SELECT movie_id FROM profile_movies WHERE exclusion_reason IS NOT NULL OR exclusion_updated_at IS NOT NULL);
        INSERT INTO sync_outbox (entity, record_id) SELECT 'movie', sync_id FROM movies WHERE is_shared = 1 ORDER BY id;
        INSERT INTO sync_outbox (entity, record_id) SELECT 'profile', sync_id FROM profiles ORDER BY id;
        INSERT INTO sync_outbox (entity, record_id) SELECT 'profile', sync_id FROM deleted_profiles;
        INSERT INTO sync_outbox (entity, record_id) SELECT 'duel', sync_id FROM duels ORDER BY profile_id, position;
        INSERT INTO sync_outbox (entity, record_id) SELECT 'duel', sync_id FROM cancelled_duels;
        INSERT INTO sync_outbox (entity, record_id)
        SELECT 'exclusion', p.sync_id || ':' || m.sync_id
        FROM profile_movies e JOIN profiles p ON p.id = e.profile_id JOIN movies m ON m.id = e.movie_id
        WHERE e.exclusion_reason IS NOT NULL OR e.exclusion_updated_at IS NOT NULL;
        """;

    public async Task<SyncState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleAsync<StateRow>(new CommandDefinition(
            "SELECT device_id, group_id, group_key, cursor, cursor_proof, last_synced_at FROM sync_state;",
            cancellationToken: cancellationToken));
        return new SyncState(row.DeviceId, row.GroupId, row.GroupKey, row.Cursor, row.CursorProof, row.LastSyncedAt);
    }

    public Task IdentifyDeviceAsync(string location, CancellationToken cancellationToken = default) => ExecuteAsync(
        """
        UPDATE sync_state
        SET device_id = CASE WHEN device_location IS NULL THEN device_id ELSE lower(hex(randomblob(16))) END,
            device_location = @Location
        WHERE device_location IS NOT @Location;
        """,
        new { Location = location },
        cancellationToken);

    public async Task<IReadOnlyList<SyncRecord>> ReadAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        return await ReadAllAsync(connection, transaction, cancellationToken);
    }

    public async Task<IReadOnlyList<LocalProfile>> ReadLocalProfilesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await ReadLocalProfilesAsync(connection, null, cancellationToken);
    }

    public async Task<int> CountPendingAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM sync_outbox;", cancellationToken: cancellationToken));
    }

    public async Task BackUpAsync(string backupsDirectory, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        DatabaseBackup.Create(connection, backupsDirectory, BackupLabel, timeProvider);
    }

    public Task StartAsync(string groupId, byte[] groupKey, CancellationToken cancellationToken = default) => InTransactionAsync(
        async (connection, transaction) =>
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE sync_state SET is_tracking = 0; DELETE FROM sync_deferred; DELETE FROM deleted_profiles;" + EnqueueEverythingSql,
                transaction: transaction,
                cancellationToken: cancellationToken));
            await SaveLinkAsync(connection, transaction, groupId, groupKey, 0, null, cancellationToken);
            return true;
        },
        cancellationToken);

    public Task<bool> RestartAsync(string groupId, CancellationToken cancellationToken = default) => InTransactionAsync(
        async (connection, transaction) =>
        {
            var isCurrent = await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE sync_state SET cursor = 0, cursor_proof = NULL, is_tracking = 0 WHERE group_id = @GroupId;",
                new { GroupId = groupId },
                transaction,
                cancellationToken: cancellationToken)) > 0;
            if (isCurrent)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    EnqueueEverythingSql + "UPDATE sync_state SET is_tracking = 1;",
                    transaction: transaction,
                    cancellationToken: cancellationToken));
            }

            return isCurrent;
        },
        cancellationToken);

    public Task JoinAsync(GroupJoin group, IReadOnlyDictionary<long, string> sharedProfileIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(sharedProfileIds);

        return InTransactionAsync(
            async (connection, transaction) =>
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE sync_state SET is_tracking = 0; DELETE FROM sync_outbox; DELETE FROM sync_deferred; DELETE FROM deleted_profiles;",
                    transaction: transaction,
                    cancellationToken: cancellationToken));

                await PlaceProfilesAsync(connection, transaction, group, sharedProfileIds, cancellationToken);
                var result = await new SyncMerger(connection, transaction, timeProvider.GetUtcNow(), cancellationToken).MergeAsync(group.Records);
                await SaveDeferredAsync(connection, transaction, result.Deferred, cancellationToken);
                await EnqueueMissingAsync(connection, transaction, group.Records, cancellationToken);
                await SaveLinkAsync(connection, transaction, group.GroupId, group.GroupKey, group.Cursor, timeProvider.GetUtcNow(), cancellationToken);
                return true;
            },
            cancellationToken);
    }

    public Task LeaveAsync(CancellationToken cancellationToken = default) => ExecuteAsync(ForgetLinkSql, null, cancellationToken);

    public async Task<OutboxBatch> ReadOutboxAsync(int limit, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var entries = (await connection.QueryAsync<OutboxRow>(new CommandDefinition(
            "SELECT seq, entity, record_id FROM sync_outbox ORDER BY seq LIMIT @Limit;",
            new { Limit = limit },
            transaction,
            cancellationToken: cancellationToken))).ToList();
        if (entries.Count == 0)
        {
            return new OutboxBatch(0, []);
        }

        var ids = entries.ToLookup(entry => entry.Entity, entry => entry.RecordId, StringComparer.Ordinal);
        var records = new List<SyncRecord>();
        foreach (var (entity, sql) in new[]
        {
            (SyncRecord.Movie, SelectMoviesSql + " WHERE m.sync_id IN @Ids;"),
            (SyncRecord.Profile, $"SELECT * FROM ({SelectProfilesSql}) WHERE id IN @Ids;"),
            (SyncRecord.Duel, SelectDuelsSql + " WHERE d.sync_id IN @Ids;"),
            (SyncRecord.Duel, SelectCancelledDuelsSql + " WHERE c.sync_id IN @Ids;"),
            (SyncRecord.Exclusion, SelectExclusionsSql + " WHERE p.sync_id IN @ProfileIds AND m.sync_id IN @MovieIds;"),
        })
        {
            var recordIds = ids[entity].ToHashSet(StringComparer.Ordinal);
            if (recordIds.Count == 0)
            {
                continue;
            }

            var found = await connection.QueryAsync<SyncRecord>(new CommandDefinition(
                sql,
                entity == SyncRecord.Exclusion
                    ? new { ProfileIds = recordIds.Select(id => id.Split(':')[0]).Distinct(), MovieIds = recordIds.Select(id => id.Split(':')[1]).Distinct() }
                    : new { Ids = recordIds },
                transaction,
                cancellationToken: cancellationToken));
            records.AddRange(found.Where(record => recordIds.Contains(record.Id)));
        }

        return new OutboxBatch(entries[^1].Seq, records);
    }

    public Task AcknowledgeAsync(long lastSeq, CancellationToken cancellationToken = default) =>
        ExecuteAsync("DELETE FROM sync_outbox WHERE seq <= @LastSeq;", new { LastSeq = lastSeq }, cancellationToken);

    public Task SaveCursorProofAsync(string groupId, long cursor, byte[] proof, CancellationToken cancellationToken = default) => ExecuteAsync(
        "UPDATE sync_state SET cursor_proof = @Proof WHERE group_id = @GroupId AND cursor = @Cursor;",
        new { GroupId = groupId, Cursor = cursor, Proof = proof },
        cancellationToken);

    public Task<IReadOnlyList<long>> ApplyAsync(
        string groupId,
        IReadOnlyList<SyncRecord> records,
        long cursor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);

        return InTransactionAsync<IReadOnlyList<long>>(
            async (connection, transaction) =>
            {
                var isCurrent = await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE sync_state SET is_tracking = 0 WHERE group_id = @GroupId;",
                    new { GroupId = groupId },
                    transaction,
                    cancellationToken: cancellationToken)) > 0;
                if (!isCurrent)
                {
                    return [];
                }

                IReadOnlyList<long> changedProfileIds = [];
                if (records.Count > 0)
                {
                    var waiting = await TakeDeferredAsync(connection, transaction, cancellationToken);
                    var result = await new SyncMerger(connection, transaction, timeProvider.GetUtcNow(), cancellationToken).MergeAsync([.. waiting, .. records]);
                    await SaveDeferredAsync(connection, transaction, result.Deferred, cancellationToken);
                    await EnqueueAsync(connection, transaction, result.ToSend, cancellationToken);
                    changedProfileIds = result.ChangedProfileIds;
                }

                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE sync_state
                    SET is_tracking = 1,
                        cursor_proof = CASE WHEN @Cursor > cursor THEN NULL ELSE cursor_proof END,
                        cursor = MAX(cursor, @Cursor),
                        last_synced_at = @Now;
                    """,
                    new { Cursor = cursor, Now = timeProvider.GetUtcNow() },
                    transaction,
                    cancellationToken: cancellationToken));
                return changedProfileIds;
            },
            cancellationToken);
    }

    public Task<SyncMergeResult> MergeAsync(IReadOnlyList<SyncRecord> records, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);

        return InTransactionAsync(
            (connection, transaction) => new SyncMerger(connection, transaction, timeProvider.GetUtcNow(), cancellationToken).MergeAsync(records),
            cancellationToken);
    }

    public async Task JoinProfileAsync(long profileId, string sharedProfileId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sharedProfileId);

        await ExecuteAsync(FollowSharedProfileSql, new { ProfileId = profileId, SharedProfileId = sharedProfileId }, cancellationToken);
    }

    private static async Task<List<SyncRecord>> ReadAllAsync(SqliteConnection connection, DbTransaction transaction, CancellationToken cancellationToken)
    {
        var records = new List<SyncRecord>();
        foreach (var sql in new[] { ReadMoviesSql, ReadProfilesSql, ReadDuelsSql, ReadCancelledDuelsSql, ReadExclusionsSql })
        {
            records.AddRange(await connection.QueryAsync<SyncRecord>(new CommandDefinition(sql, transaction: transaction, cancellationToken: cancellationToken)));
        }

        return records;
    }

    private static async Task<IReadOnlyList<LocalProfile>> ReadLocalProfilesAsync(
        SqliteConnection connection,
        DbTransaction? transaction,
        CancellationToken cancellationToken)
    {
        var profiles = await connection.QueryAsync<LocalProfileRow>(new CommandDefinition(
            """
            SELECT id, sync_id, name,
                   (SELECT COUNT(*) FROM duels d WHERE d.profile_id = p.id AND d.winner_movie_id IS NOT NULL) AS duel_count,
                   NOT EXISTS (SELECT 1 FROM duels d WHERE d.profile_id = p.id)
                   AND NOT EXISTS (SELECT 1 FROM profile_movies e WHERE e.profile_id = p.id AND e.exclusion_reason IS NOT NULL) AS is_untouched
            FROM profiles p
            ORDER BY id;
            """,
            transaction: transaction,
            cancellationToken: cancellationToken));

        return [.. profiles.Select(row => new LocalProfile(row.Id, row.SyncId, row.Name, row.DuelCount, row.IsUntouched))];
    }

    private static async Task PlaceProfilesAsync(
        SqliteConnection connection,
        DbTransaction transaction,
        GroupJoin group,
        IReadOnlyDictionary<long, string> sharedProfileIds,
        CancellationToken cancellationToken)
    {
        var sharedIds = group.SharedProfiles.Select(profile => profile.SyncId).ToHashSet(StringComparer.Ordinal);
        foreach (var profile in await ReadLocalProfilesAsync(connection, transaction, cancellationToken))
        {
            var sharedProfileId = sharedIds.Contains(profile.SyncId) ? profile.SyncId : sharedProfileIds.GetValueOrDefault(profile.Id);
            var sql = sharedProfileId is not null
                ? FollowSharedProfileSql
                : profile.IsUntouched && sharedIds.Count > 0
                    ? "DELETE FROM profiles WHERE id = @ProfileId;"
                    : group.IsDeleted(profile.SyncId)
                        ? "UPDATE profiles SET sync_id = lower(hex(randomblob(16))) WHERE id = @ProfileId;"
                        : null;
            if (group.IsDeleted(profile.SyncId))
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    DELETE FROM cancelled_duels WHERE profile_id = @ProfileId;
                    UPDATE duels SET sync_id = lower(hex(randomblob(16))) WHERE profile_id = @ProfileId;
                    """,
                    new { ProfileId = profile.Id },
                    transaction,
                    cancellationToken: cancellationToken));
            }

            if (sql is not null)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    sql,
                    new { ProfileId = profile.Id, SharedProfileId = sharedProfileId },
                    transaction,
                    cancellationToken: cancellationToken));
            }
        }
    }

    private static async Task EnqueueMissingAsync(
        SqliteConnection connection,
        DbTransaction transaction,
        IReadOnlyList<SyncRecord> received,
        CancellationToken cancellationToken)
    {
        var known = received.ToHashSet();
        var knownDuels = received.Where(record => record.Entity == SyncRecord.Duel).Select(record => (record.Id, record.IsDeleted == true)).ToHashSet();

        var missing = (await ReadAllAsync(connection, transaction, cancellationToken))
            .Where(record => record.Entity == SyncRecord.Duel ? !knownDuels.Contains((record.Id, record.IsDeleted == true)) : !known.Contains(record))
            .ToList();
        var movieIds = missing
            .SelectMany(record => new[] { record.LeftMovieId, record.RightMovieId, record.MovieId })
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        var toSend = missing.Where(record => record.Entity != SyncRecord.Movie || record.UpdatedAt is not null || record.LibraryUpdatedAt is not null || movieIds.Contains(record.Id)).ToList();

        await connection.ExecuteAsync(new CommandDefinition("UPDATE movies SET is_shared = 0;", transaction: transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE movies SET is_shared = 1 WHERE sync_id = @Id;",
            toSend.Where(record => record.Entity == SyncRecord.Movie).Select(record => new { record.Id }),
            transaction,
            cancellationToken: cancellationToken));
        await EnqueueAsync(connection, transaction, toSend, cancellationToken);
    }

    private static Task<int> EnqueueAsync(
        SqliteConnection connection,
        DbTransaction transaction,
        IEnumerable<SyncRecord> records,
        CancellationToken cancellationToken) => connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO sync_outbox (entity, record_id) VALUES (@Entity, @Id);",
            records.Select(record => new { record.Entity, record.Id }),
            transaction,
            cancellationToken: cancellationToken));

    private static async Task<List<SyncRecord>> TakeDeferredAsync(SqliteConnection connection, DbTransaction transaction, CancellationToken cancellationToken)
    {
        var contents = await connection.QueryAsync<byte[]>(new CommandDefinition(
            "SELECT content FROM sync_deferred;", transaction: transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition("DELETE FROM sync_deferred;", transaction: transaction, cancellationToken: cancellationToken));
        return [.. contents.Select(content => SyncRecord.FromJson(content)).OfType<SyncRecord>()];
    }

    private static Task<int> SaveDeferredAsync(
        SqliteConnection connection,
        DbTransaction transaction,
        IEnumerable<SyncRecord> records,
        CancellationToken cancellationToken) => connection.ExecuteAsync(new CommandDefinition(
            "INSERT OR REPLACE INTO sync_deferred (entity, record_id, content) VALUES (@Entity, @Id, @Content);",
            records.Where(record => record.IsKnown).Select(record => new { record.Entity, record.Id, Content = record.ToJson() }),
            transaction,
            cancellationToken: cancellationToken));

    private static Task<int> SaveLinkAsync(
        SqliteConnection connection,
        DbTransaction transaction,
        string groupId,
        byte[] groupKey,
        long cursor,
        DateTimeOffset? syncedAt,
        CancellationToken cancellationToken) => connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sync_state
            SET group_id = @GroupId, group_key = @GroupKey, cursor = @Cursor, cursor_proof = NULL, is_tracking = 1, last_synced_at = @SyncedAt;
            """,
            new { GroupId = groupId, GroupKey = groupKey, Cursor = cursor, SyncedAt = syncedAt },
            transaction,
            cancellationToken: cancellationToken));

    private async Task ExecuteAsync(string sql, object? parameters, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
    }

    private async Task<T> InTransactionAsync<T>(Func<SqliteConnection, DbTransaction, Task<T>> action, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var result = await action(connection, transaction);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private sealed class StateRow
    {
        public required string DeviceId { get; init; }

        public string? GroupId { get; init; }

        public byte[]? GroupKey { get; init; }

        public long Cursor { get; init; }

        public byte[]? CursorProof { get; init; }

        public DateTimeOffset? LastSyncedAt { get; init; }
    }

    private sealed class OutboxRow
    {
        public long Seq { get; init; }

        public required string Entity { get; init; }

        public required string RecordId { get; init; }
    }

    private sealed class LocalProfileRow
    {
        public long Id { get; init; }

        public required string SyncId { get; init; }

        public required string Name { get; init; }

        public int DuelCount { get; init; }

        public bool IsUntouched { get; init; }
    }
}

using System.Data.Common;
using Cinelo.Core.Data;
using Dapper;

namespace Cinelo.Core.Sync;

public sealed class SyncStore(ISqliteConnectionFactory connectionFactory, TimeProvider timeProvider) : ISyncStore
{
    private const string ReadMoviesSql =
        """
        SELECT 'movie' AS entity, m.sync_id AS id, m.title, m.original_title, m.release_year, m.runtime_minutes, m.director, m.genres,
               CASE WHEN m.catalog_id NOT LIKE 'import:%' THEN m.catalog_id END AS catalog_id,
               m.catalog_themes, m.tmdb_id, m.for_children, m.for_children_updated_at AS updated_at
        FROM movies m
        WHERE m.for_children_updated_at IS NOT NULL
           OR m.id IN (SELECT left_movie_id FROM duels UNION SELECT right_movie_id FROM duels)
           OR m.id IN (SELECT movie_id FROM profile_movies WHERE exclusion_reason IS NOT NULL OR exclusion_updated_at IS NOT NULL)
        ORDER BY m.id;
        """;

    internal const string ReadProfilesSql =
        """
        SELECT 'profile' AS entity, sync_id AS id, name, kind, source, reset_position, updated_at, NULL AS is_deleted FROM profiles
        UNION ALL
        SELECT 'profile', sync_id, NULL, NULL, NULL, NULL, NULL, 1 FROM deleted_profiles
        ORDER BY id;
        """;

    private const string ReadDuelsSql =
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
        ORDER BY d.profile_id, d.position, d.sync_id;
        """;

    internal const string ReadCancelledDuelsSql =
        """
        SELECT 'duel' AS entity, c.sync_id AS id, p.sync_id AS profile_id, 1 AS is_deleted
        FROM cancelled_duels c JOIN profiles p ON p.id = c.profile_id
        ORDER BY c.sync_id;
        """;

    private const string ReadExclusionsSql =
        """
        SELECT 'exclusion' AS entity, p.sync_id || ':' || m.sync_id AS id, p.sync_id AS profile_id, m.sync_id AS movie_id,
               e.exclusion_reason, COALESCE(e.exclusion_updated_at, e.updated_at) AS updated_at
        FROM profile_movies e
        JOIN profiles p ON p.id = e.profile_id
        JOIN movies m ON m.id = e.movie_id
        WHERE e.exclusion_reason IS NOT NULL OR e.exclusion_updated_at IS NOT NULL
        ORDER BY e.profile_id, e.movie_id;
        """;

    public async Task<IReadOnlyList<SyncRecord>> ReadAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var records = new List<SyncRecord>();
        foreach (var sql in new[] { ReadMoviesSql, ReadProfilesSql, ReadDuelsSql, ReadCancelledDuelsSql, ReadExclusionsSql })
        {
            records.AddRange(await connection.QueryAsync<SyncRecord>(new CommandDefinition(sql, transaction: transaction, cancellationToken: cancellationToken)));
        }

        return records;
    }

    public async Task<SyncMergeResult> MergeAsync(IReadOnlyList<SyncRecord> records, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using DbTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);

        var result = await new SyncMerger(connection, transaction, timeProvider.GetUtcNow(), cancellationToken).MergeAsync(records);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task JoinProfileAsync(long profileId, string sharedProfileId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sharedProfileId);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE profiles
            SET sync_id = @SharedProfileId, reset_position = 0, updated_at = '1970-01-01T00:00:00Z'
            WHERE id = @ProfileId;
            """,
            new { ProfileId = profileId, SharedProfileId = sharedProfileId },
            cancellationToken: cancellationToken));
    }
}

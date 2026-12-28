using Cinelo.Core.Data;
using Cinelo.Core.Movies;
using Cinelo.Core.Sync;
using Dapper;

namespace Cinelo.Core.Profiles;

public sealed class ProfileRepository(ISqliteConnectionFactory connectionFactory) : IProfileRepository
{
    private static readonly TimeSpan _undoResetPeriod = TimeSpan.FromDays(30);

    public async Task<IReadOnlyList<Profile>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var profiles = await connection.QueryAsync<Profile>(new CommandDefinition(
            """
            SELECT id, name, kind, source, last_used_at,
                   (SELECT COUNT(*) FROM duels d WHERE d.profile_id = profiles.id AND d.winner_movie_id IS NOT NULL) AS duel_count
            FROM profiles
            ORDER BY id;
            """,
            cancellationToken: cancellationToken));

        return [.. profiles];
    }

    public async Task<Profile> AddAsync(string name, ProfileKind kind, ProfileSource source, DateTimeOffset timestamp, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT INTO profiles (name, kind, source, created_at, updated_at)
            VALUES (@Name, @Kind, @Source, @Timestamp, @Timestamp)
            RETURNING id;
            """,
            new { Name = name.Trim(), Kind = ProfileKindCodes.ToCode(kind), Source = ProfileSourceCodes.ToCode(source), Timestamp = timestamp },
            cancellationToken: cancellationToken));

        return new Profile { Id = id, Name = name.Trim(), Kind = kind, Source = source };
    }

    public async Task UpdateAsync(long profileId, string name, ProfileKind kind, ProfileSource source, DateTimeOffset timestamp, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            $"UPDATE profiles SET name = @Name, kind = @Kind, source = @Source, updated_at = {ChangeDates.Next("updated_at")} WHERE id = @ProfileId;",
            new { ProfileId = profileId, Name = name.Trim(), Kind = ProfileKindCodes.ToCode(kind), Source = ProfileSourceCodes.ToCode(source), Timestamp = timestamp },
            cancellationToken: cancellationToken));
    }

    public async Task DeleteAsync(long profileId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT OR IGNORE INTO deleted_profiles (sync_id) SELECT sync_id FROM profiles WHERE id = @ProfileId;
            DELETE FROM profiles WHERE id = @ProfileId;
            """,
            new { ProfileId = profileId },
            cancellationToken: cancellationToken));
    }

    public async Task ResetRankingAsync(long profileId, DateTimeOffset timestamp, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE profiles
            SET reset_position = MAX(
                reset_position + 1,
                CAST(strftime('%s', @Timestamp) AS INTEGER) * 1000,
                COALESCE((SELECT MAX(position) FROM duels WHERE profile_id = @ProfileId), 0))
            WHERE id = @ProfileId;
            DELETE FROM erased_duels
            WHERE profile_id = @ProfileId AND EXISTS (SELECT 1 FROM duels WHERE profile_id = @ProfileId);
            INSERT INTO erased_duels (
                profile_id, left_movie_id, right_movie_id, winner_movie_id,
                left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at, erased_at)
            SELECT profile_id, left_movie_id, right_movie_id, winner_movie_id,
                   COALESCE(recorded_left_elo_before, left_elo_before), COALESCE(recorded_right_elo_before, right_elo_before),
                   COALESCE(recorded_left_elo_after, left_elo_after), COALESCE(recorded_right_elo_after, right_elo_after),
                   created_at, @Timestamp
            FROM duels
            WHERE profile_id = @ProfileId
            ORDER BY position, sync_id;
            DELETE FROM duels WHERE profile_id = @ProfileId;
            DELETE FROM profile_movies WHERE profile_id = @ProfileId AND exclusion_reason IS NULL AND exclusion_updated_at IS NULL;
            UPDATE profile_movies
            SET elo_rating = @InitialRating, duel_count = 0, win_count = 0, last_duel_at = NULL, updated_at = @Timestamp
            WHERE profile_id = @ProfileId;
            """,
            new { ProfileId = profileId, InitialRating = Movie.InitialEloRating, Timestamp = timestamp },
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<long, int>> CountErasedDuelsAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var counts = await connection.QueryAsync<(long ProfileId, int DuelCount)>(new CommandDefinition(
            """
            SELECT profile_id, COUNT(*)
            FROM erased_duels
            WHERE winner_movie_id IS NOT NULL AND erased_at > @Since
            GROUP BY profile_id;
            """,
            new { Since = now - _undoResetPeriod },
            cancellationToken: cancellationToken));

        return counts.ToDictionary(count => count.ProfileId, count => count.DuelCount);
    }

    public async Task UndoResetAsync(long profileId, DateTimeOffset timestamp, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var lastId = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COALESCE(MAX(id), 0) FROM duels;",
            transaction: transaction,
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO duels (
                profile_id, left_movie_id, right_movie_id, winner_movie_id,
                left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            SELECT profile_id, left_movie_id, right_movie_id, winner_movie_id,
                   left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at
            FROM erased_duels
            WHERE profile_id = @ProfileId
            ORDER BY id;
            UPDATE duels
            SET position = (SELECT reset_position FROM profiles WHERE id = @ProfileId) + id - @LastId
            WHERE profile_id = @ProfileId AND id > @LastId;
            DELETE FROM erased_duels WHERE profile_id = @ProfileId;
            """,
            new { ProfileId = profileId, LastId = lastId },
            transaction,
            cancellationToken: cancellationToken));

        var duplicates = await RankingReplay.RunAsync(connection, transaction, profileId, timestamp, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT OR IGNORE INTO cancelled_duels (sync_id, profile_id) VALUES (@SyncId, @ProfileId);
            DELETE FROM duels WHERE sync_id = @SyncId;
            """,
            duplicates.Select(duel => new { duel.SyncId, ProfileId = profileId }),
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task MarkUsedAsync(long profileId, DateTimeOffset timestamp, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE profiles SET last_used_at = @Timestamp WHERE id = @ProfileId;",
            new { ProfileId = profileId, Timestamp = timestamp },
            cancellationToken: cancellationToken));
    }
}

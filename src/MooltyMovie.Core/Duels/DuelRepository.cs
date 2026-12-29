using Dapper;
using MooltyMovie.Core.Data;

namespace MooltyMovie.Core.Duels;

public sealed class DuelRepository(ISqliteConnectionFactory connectionFactory) : IDuelRepository
{
    public async Task<IReadOnlyList<DuelSummary>> GetHistoryNewestFirstAsync(long profileId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var duels = await connection.QueryAsync<DuelSummary>(new CommandDefinition(
            """
            SELECT left_movie_id AS LeftMovieId, right_movie_id AS RightMovieId, winner_movie_id AS WinnerMovieId
            FROM duels
            WHERE profile_id = @ProfileId
            ORDER BY position DESC, sync_id DESC;
            """,
            new { ProfileId = profileId },
            cancellationToken: cancellationToken));

        return [.. duels];
    }

    public async Task<int> CountDecidedAsync(long profileId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM duels WHERE profile_id = @ProfileId AND winner_movie_id IS NOT NULL;",
            new { ProfileId = profileId },
            cancellationToken: cancellationToken));
    }

    public async Task SaveAsync(DuelRecord duel, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(duel);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (@ProfileId, @LeftMovieId, @RightMovieId, @WinnerMovieId, @LeftEloBefore, @RightEloBefore, @LeftEloAfter, @RightEloAfter, @CreatedAt);
            """,
            duel,
            transaction,
            cancellationToken: cancellationToken));

        if (duel.WinnerMovieId is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, last_duel_at, updated_at)
                VALUES (@ProfileId, @MovieId, @EloAfter, 1, @Won, @CreatedAt, @CreatedAt)
                ON CONFLICT (profile_id, movie_id) DO UPDATE
                SET elo_rating = excluded.elo_rating,
                    duel_count = duel_count + 1,
                    win_count = win_count + excluded.win_count,
                    last_duel_at = excluded.last_duel_at,
                    updated_at = excluded.updated_at;
                """,
                new[]
                {
                    new { duel.ProfileId, MovieId = duel.LeftMovieId, EloAfter = duel.LeftEloAfter, Won = duel.WinnerMovieId == duel.LeftMovieId ? 1 : 0, duel.CreatedAt },
                    new { duel.ProfileId, MovieId = duel.RightMovieId, EloAfter = duel.RightEloAfter, Won = duel.WinnerMovieId == duel.RightMovieId ? 1 : 0, duel.CreatedAt },
                },
                transaction,
                cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<DuelRecord?> UndoLastAsync(long profileId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var duel = await connection.QuerySingleOrDefaultAsync<DuelRecord>(new CommandDefinition(
            "SELECT * FROM duels WHERE profile_id = @ProfileId ORDER BY position DESC, sync_id DESC LIMIT 1;",
            new { ProfileId = profileId },
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (duel is null)
        {
            return null;
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT OR IGNORE INTO cancelled_duels (sync_id, profile_id) SELECT sync_id, profile_id FROM duels WHERE id = @Id;
            DELETE FROM duels WHERE id = @Id;
            """,
            duel,
            transaction,
            cancellationToken: cancellationToken));

        if (duel.WinnerMovieId is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE profile_movies
                SET elo_rating = CASE movie_id WHEN @LeftMovieId THEN @LeftEloBefore ELSE @RightEloBefore END,
                    duel_count = duel_count - 1,
                    win_count = win_count - CASE WHEN movie_id = @WinnerMovieId THEN 1 ELSE 0 END,
                    last_duel_at = (
                        SELECT MAX(d.created_at)
                        FROM duels d
                        WHERE d.profile_id = profile_movies.profile_id
                          AND d.winner_movie_id IS NOT NULL
                          AND (d.left_movie_id = profile_movies.movie_id OR d.right_movie_id = profile_movies.movie_id)),
                    updated_at = strftime('%Y-%m-%dT%H:%M:%SZ', 'now')
                WHERE profile_id = @ProfileId AND movie_id IN (@LeftMovieId, @RightMovieId);
                """,
                duel,
                transaction,
                cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        return duel;
    }
}

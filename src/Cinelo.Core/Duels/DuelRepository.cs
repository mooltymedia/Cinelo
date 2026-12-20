using Cinelo.Core.Data;
using Dapper;

namespace Cinelo.Core.Duels;

public sealed class DuelRepository(ISqliteConnectionFactory connectionFactory) : IDuelRepository
{
    public async Task<IReadOnlyList<DuelSummary>> GetHistoryNewestFirstAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var duels = await connection.QueryAsync<DuelSummary>(new CommandDefinition(
            """
            SELECT left_movie_id AS LeftMovieId, right_movie_id AS RightMovieId, winner_movie_id AS WinnerMovieId
            FROM duels
            ORDER BY id DESC;
            """,
            cancellationToken: cancellationToken));

        return [.. duels];
    }

    public async Task<int> CountDecidedAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM duels WHERE winner_movie_id IS NOT NULL;",
            cancellationToken: cancellationToken));
    }

    public async Task SaveAsync(DuelRecord duel, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(duel);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO duels (left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (@LeftMovieId, @RightMovieId, @WinnerMovieId, @LeftEloBefore, @RightEloBefore, @LeftEloAfter, @RightEloAfter, @CreatedAt);
            """,
            duel,
            transaction,
            cancellationToken: cancellationToken));

        if (duel.WinnerMovieId is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE movies
                SET elo_rating = CASE id WHEN @LeftMovieId THEN @LeftEloAfter ELSE @RightEloAfter END,
                    duel_count = duel_count + 1,
                    win_count = win_count + CASE WHEN id = @WinnerMovieId THEN 1 ELSE 0 END,
                    last_duel_at = @CreatedAt,
                    updated_at = @CreatedAt
                WHERE id IN (@LeftMovieId, @RightMovieId);
                """,
                duel,
                transaction,
                cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<DuelRecord?> UndoLastAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var duel = await connection.QuerySingleOrDefaultAsync<DuelRecord>(new CommandDefinition(
            "SELECT * FROM duels ORDER BY id DESC LIMIT 1;",
            transaction: transaction,
            cancellationToken: cancellationToken));

        if (duel is null)
        {
            return null;
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM duels WHERE id = @Id;",
            duel,
            transaction,
            cancellationToken: cancellationToken));

        if (duel.WinnerMovieId is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE movies
                SET elo_rating = CASE id WHEN @LeftMovieId THEN @LeftEloBefore ELSE @RightEloBefore END,
                    duel_count = duel_count - 1,
                    win_count = win_count - CASE WHEN id = @WinnerMovieId THEN 1 ELSE 0 END,
                    last_duel_at = (
                        SELECT MAX(d.created_at)
                        FROM duels d
                        WHERE d.winner_movie_id IS NOT NULL
                          AND (d.left_movie_id = movies.id OR d.right_movie_id = movies.id)),
                    updated_at = strftime('%Y-%m-%dT%H:%M:%SZ', 'now')
                WHERE id IN (@LeftMovieId, @RightMovieId);
                """,
                duel,
                transaction,
                cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        return duel;
    }
}

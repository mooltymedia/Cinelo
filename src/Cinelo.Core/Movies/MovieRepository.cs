using Cinelo.Core.Data;
using Dapper;

namespace Cinelo.Core.Movies;

public sealed class MovieRepository(ISqliteConnectionFactory connectionFactory) : IMovieRepository
{
    public async Task<IReadOnlyList<Movie>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var movies = await connection.QueryAsync<Movie>(new CommandDefinition(
            "SELECT * FROM movies ORDER BY id;",
            cancellationToken: cancellationToken));

        return [.. movies];
    }

    public async Task<int> CountPresentAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM movies WHERE is_present = 1;",
            cancellationToken: cancellationToken));
    }

    public async Task SaveLibraryChangesAsync(MovieLibraryChanges changes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);

        if (!changes.HasChanges)
        {
            return;
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO movies (tmdb_id, file_name, title, release_year, created_at, updated_at)
            VALUES (@TmdbId, @FileName, @Title, @ReleaseYear, @Timestamp, @Timestamp);
            """,
            changes.AddedFiles.Select(file => new
            {
                file.TmdbId,
                file.FileName,
                file.Title,
                file.ReleaseYear,
                changes.Timestamp,
            }),
            transaction,
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE movies
            SET file_name = @FileName,
                title = CASE WHEN @UpdateTitleAndYear THEN @Title ELSE title END,
                release_year = CASE WHEN @UpdateTitleAndYear THEN @ReleaseYear ELSE release_year END,
                is_present = 1,
                updated_at = @Timestamp
            WHERE id = @MovieId;
            """,
            changes.UpdatedFiles.Select(update => new
            {
                update.MovieId,
                update.File.FileName,
                update.File.Title,
                update.File.ReleaseYear,
                update.UpdateTitleAndYear,
                changes.Timestamp,
            }),
            transaction,
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE movies SET is_present = 0, updated_at = @Timestamp WHERE id = @MovieId;",
            changes.MissingMovieIds.Select(movieId => new { MovieId = movieId, changes.Timestamp }),
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
    }
}

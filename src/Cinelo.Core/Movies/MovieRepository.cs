using Cinelo.Core.Data;
using Cinelo.Core.Tmdb;
using Dapper;

namespace Cinelo.Core.Movies;

public sealed class MovieRepository(ISqliteConnectionFactory connectionFactory) : IMovieRepository
{
    public async Task<IReadOnlyList<Movie>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var movies = await connection.QueryAsync<Movie>(new CommandDefinition(
            $"""
            SELECT *,
                   CASE exclusion_reason
                       WHEN '{MovieExclusionCodes.NotSeen}' THEN {(int)MovieExclusion.NotSeen}
                       WHEN '{MovieExclusionCodes.NotInterested}' THEN {(int)MovieExclusion.NotInterested}
                   END AS exclusion
            FROM movies
            ORDER BY id;
            """,
            cancellationToken: cancellationToken));

        return [.. movies];
    }

    public async Task SetExclusionAsync(
        long movieId,
        MovieExclusion? exclusion,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE movies SET exclusion_reason = @ExclusionReason, updated_at = @Timestamp WHERE id = @MovieId;",
            new { MovieId = movieId, ExclusionReason = MovieExclusionCodes.ToCode(exclusion), Timestamp = timestamp },
            cancellationToken: cancellationToken));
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

    public async Task SaveMetadataAsync(
        long movieId,
        TmdbMovieDetails details,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(details);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE movies
            SET title = @Title,
                original_title = @OriginalTitle,
                release_year = COALESCE(@ReleaseYear, release_year),
                runtime_minutes = @RuntimeMinutes,
                genres = @Genres,
                director = @Director,
                overview = @Overview,
                tmdb_poster_path = @PosterPath,
                metadata_updated_at = @Timestamp,
                updated_at = @Timestamp
            WHERE id = @MovieId;
            """,
            new
            {
                MovieId = movieId,
                details.Title,
                details.OriginalTitle,
                details.ReleaseYear,
                details.RuntimeMinutes,
                details.Genres,
                details.Director,
                details.Overview,
                details.PosterPath,
                Timestamp = timestamp,
            },
            cancellationToken: cancellationToken));
    }

    public async Task SavePosterFileNameAsync(
        long movieId,
        string posterFileName,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE movies SET poster_file_name = @PosterFileName, updated_at = @Timestamp WHERE id = @MovieId;",
            new { MovieId = movieId, PosterFileName = posterFileName, Timestamp = timestamp },
            cancellationToken: cancellationToken));
    }
}

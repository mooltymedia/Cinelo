using Cinelo.Core.Catalog;
using Cinelo.Core.Data;
using Cinelo.Core.Profiles;
using Cinelo.Core.Tmdb;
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

    public async Task<IReadOnlyList<Movie>> GetForProfileAsync(Profile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var (availability, filter) = profile.Source switch
        {
            ProfileSource.Catalog => ("m.is_in_catalog", "m.catalog_id IS NOT NULL"),
            ProfileSource.Both => ("MAX(m.is_present, m.is_in_catalog)", "1 = 1"),
            _ => ("m.is_present", "m.file_name IS NOT NULL"),
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var movies = await connection.QueryAsync<Movie>(new CommandDefinition(
            $"""
            SELECT m.id, m.tmdb_id, m.file_name, m.catalog_id, m.catalog_themes, m.is_in_catalog, m.title, m.original_title,
                   m.release_year, m.runtime_minutes, m.genres, m.director, m.overview, m.tmdb_poster_path, m.poster_file_name, m.is_adult,
                   m.metadata_updated_at, m.tmdb_language, m.for_children, m.created_at, m.updated_at,
                   {availability} AS is_present,
                   CAST(COALESCE(p.elo_rating, {Movie.InitialEloRating.ToString(System.Globalization.CultureInfo.InvariantCulture)}) AS REAL) AS elo_rating,
                   COALESCE(p.duel_count, 0) AS duel_count,
                   COALESCE(p.win_count, 0) AS win_count,
                   p.last_duel_at AS last_duel_at,
                   CASE p.exclusion_reason
                       WHEN '{MovieExclusionCodes.NotSeen}' THEN {(int)MovieExclusion.NotSeen}
                       WHEN '{MovieExclusionCodes.NotInterested}' THEN {(int)MovieExclusion.NotInterested}
                   END AS exclusion
            FROM movies m
            LEFT JOIN profile_movies p ON p.movie_id = m.id AND p.profile_id = @ProfileId
            WHERE {filter}
            ORDER BY m.id;
            """,
            new { ProfileId = profile.Id },
            cancellationToken: cancellationToken));

        return profile.Kind == ProfileKind.Child
            ? [.. movies.Where(movie => movie.IsForChildren)]
            : [.. movies];
    }

    public async Task SetExclusionAsync(
        long profileId,
        long movieId,
        MovieExclusion? exclusion,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            $"""
            INSERT INTO profile_movies (profile_id, movie_id, exclusion_reason, exclusion_updated_at, updated_at)
            VALUES (@ProfileId, @MovieId, @ExclusionReason, @Timestamp, @Timestamp)
            ON CONFLICT (profile_id, movie_id) DO UPDATE
            SET exclusion_reason = excluded.exclusion_reason,
                exclusion_updated_at = {ChangeDates.Next("exclusion_updated_at")},
                updated_at = excluded.updated_at;
            """,
            new { ProfileId = profileId, MovieId = movieId, ExclusionReason = MovieExclusionCodes.ToCode(exclusion), Timestamp = timestamp },
            cancellationToken: cancellationToken));
    }

    public async Task SetForChildrenAsync(
        long movieId,
        bool? forChildren,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            $"UPDATE movies SET for_children = @ForChildren, for_children_updated_at = {ChangeDates.Next("for_children_updated_at")}, updated_at = @Timestamp WHERE id = @MovieId;",
            new { MovieId = movieId, ForChildren = forChildren, Timestamp = timestamp },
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

        await connection.ExecuteAsync(new CommandDefinition(
            $"""
            UPDATE movies
            SET in_library = is_present, in_library_updated_at = {ChangeDates.Next("in_library_updated_at")}
            WHERE file_name IS NOT NULL
              AND in_library IS NOT is_present
              AND (is_present = 1 OR (id IN @MissingMovieIds AND file_name NOT LIKE 'import:%'));
            """,
            new { changes.MissingMovieIds, changes.Timestamp },
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveCatalogChangesAsync(CatalogChanges changes, CancellationToken cancellationToken = default)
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
            INSERT INTO movies (
                tmdb_id, catalog_id, catalog_themes, title, original_title, release_year, runtime_minutes, director,
                is_present, is_in_catalog, created_at, updated_at)
            VALUES (
                @TmdbId, @Id, @ThemesText, @Title, @OriginalTitle, @ReleaseYear, @RuntimeMinutes, @Director,
                0, 1, @Timestamp, @Timestamp);
            """,
            changes.Added.Select(movie => ToParameters(null, movie, changes.Timestamp)),
            transaction,
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE movies
            SET catalog_id = @Id,
                catalog_themes = @ThemesText,
                is_in_catalog = 1,
                tmdb_id = CASE WHEN file_name IS NULL THEN @TmdbId ELSE tmdb_id END,
                title = CASE WHEN file_name IS NULL THEN @Title ELSE title END,
                original_title = CASE WHEN file_name IS NULL THEN @OriginalTitle ELSE original_title END,
                release_year = CASE WHEN file_name IS NULL THEN @ReleaseYear ELSE release_year END,
                runtime_minutes = CASE WHEN file_name IS NULL THEN @RuntimeMinutes ELSE runtime_minutes END,
                director = CASE WHEN file_name IS NULL THEN @Director ELSE director END,
                updated_at = @Timestamp
            WHERE id = @MovieId;
            """,
            changes.Linked.Select(link => ToParameters(link.MovieId, link.Movie, changes.Timestamp)),
            transaction,
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE movies SET is_in_catalog = 0, updated_at = @Timestamp WHERE id = @MovieId;",
            changes.RemovedMovieIds.Select(movieId => new { MovieId = movieId, changes.Timestamp }),
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
    }

    private static object ToParameters(long? movieId, CatalogMovie movie, DateTimeOffset timestamp) => new
    {
        MovieId = movieId,
        movie.Id,
        movie.TmdbId,
        movie.ThemesText,
        movie.Title,
        movie.OriginalTitle,
        movie.ReleaseYear,
        movie.RuntimeMinutes,
        movie.Director,
        Timestamp = timestamp,
    };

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
                is_adult = @IsAdult,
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
                details.IsAdult,
                Timestamp = timestamp,
            },
            cancellationToken: cancellationToken));
    }

    public async Task SaveTmdbLanguageAsync(long movieId, string language, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE movies SET tmdb_language = @Language WHERE id = @MovieId;",
            new { MovieId = movieId, Language = language },
            cancellationToken: cancellationToken));
    }

    public async Task SavePosterFileNameAsync(
        long movieId,
        string? posterFileName,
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

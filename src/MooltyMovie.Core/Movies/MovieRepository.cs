using Dapper;
using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Data;
using MooltyMovie.Core.Profiles;

namespace MooltyMovie.Core.Movies;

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

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var movies = await connection.QueryAsync<Movie>(new CommandDefinition(
            $"""
            SELECT m.id, m.catalog_id, m.is_in_catalog, m.title, m.original_title, m.release_year, m.runtime_minutes, m.director, m.region, @Selection AS selection,
                   (m.region IS NULL OR m.region IN @Regions) AS is_selected,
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
            WHERE m.is_in_catalog = 1 AND (m.region IS NULL OR m.region IN @Regions OR p.duel_count > 0)
            ORDER BY m.id;
            """,
            new { ProfileId = profile.Id, Selection = MovieSelections.ToCode(profile.MovieSelection), Regions = MovieSelections.Regions(profile.MovieSelection) },
            cancellationToken: cancellationToken));

        return [.. movies];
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
                catalog_id, title, original_title, release_year, runtime_minutes, director, region, is_in_catalog, created_at, updated_at)
            VALUES (
                @Id, @Title, @OriginalTitle, @ReleaseYear, @RuntimeMinutes, @Director, @Region, 1, @Timestamp, @Timestamp)
            ON CONFLICT (catalog_id) DO UPDATE
            SET title = excluded.title,
                original_title = excluded.original_title,
                release_year = excluded.release_year,
                runtime_minutes = excluded.runtime_minutes,
                director = excluded.director,
                region = excluded.region,
                is_in_catalog = 1,
                updated_at = excluded.updated_at;
            """,
            changes.Saved.Select(movie => new
            {
                movie.Id,
                movie.Title,
                movie.OriginalTitle,
                movie.ReleaseYear,
                movie.RuntimeMinutes,
                movie.Director,
                movie.Region,
                changes.Timestamp,
            }),
            transaction,
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE movies SET is_in_catalog = 0, updated_at = @Timestamp WHERE id = @MovieId;",
            changes.RemovedMovieIds.Select(movieId => new { MovieId = movieId, changes.Timestamp }),
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
    }
}

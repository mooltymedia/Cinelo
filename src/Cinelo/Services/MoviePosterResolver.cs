using System.IO;
using Cinelo.Core.Configuration;
using Cinelo.Core.Exchange;
using Cinelo.Core.Movies;

namespace Cinelo.Services;

public sealed class MoviePosterResolver(CineloPaths paths, CineloSettings settings)
{
    public MoviePoster Resolve(Movie movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        var artwork = movie.CatalogId is null || ImportedMovieIds.IsImported(movie.CatalogId)
            ? null
            : new CatalogArtwork(movie.CatalogId, movie.DisplayTitle, movie.ReleaseYear, movie.Director, movie.CatalogThemes);

        var useArtwork = artwork is not null
            && (!settings.OfficialPosters || (movie.FileName is null && string.IsNullOrWhiteSpace(settings.TmdbApiKey)));

        var filePath = useArtwork || movie.PosterFileName is null
            ? null
            : Path.Combine(paths.PostersDirectory, movie.PosterFileName);

        return new MoviePoster(filePath, artwork);
    }
}

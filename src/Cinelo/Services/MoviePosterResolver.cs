using System.IO;
using Cinelo.Core.Configuration;
using Cinelo.Core.Exchange;
using Cinelo.Core.Movies;

namespace Cinelo.Services;

public sealed class MoviePosterResolver(CineloPaths paths)
{
    public MoviePoster Resolve(Movie movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        var embeddedName = EmbeddedPosters.Find(movie.CatalogId);
        var isInFolder = movie.FileName is not null && !ImportedMovieIds.IsImported(movie.FileName);
        var filePath = movie.PosterFileName is not null && (isInFolder || embeddedName is null)
            ? Path.Combine(paths.PostersDirectory, movie.PosterFileName)
            : null;

        return new MoviePoster(filePath, embeddedName);
    }
}

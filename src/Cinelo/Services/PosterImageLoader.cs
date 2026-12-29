using System.Windows.Media;
using Cinelo.Core.Movies;

namespace Cinelo.Services;

public sealed class PosterImageLoader : IPosterImageLoader
{
    private const int DecodePixelWidth = 500;

    public Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movie);

        return Task.Run(() => PosterImages.Load(EmbeddedPosters.Find(movie.CatalogId), DecodePixelWidth), cancellationToken);
    }
}

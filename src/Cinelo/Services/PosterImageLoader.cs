using System.Windows.Media;
using Cinelo.Core.Movies;

namespace Cinelo.Services;

public sealed class PosterImageLoader(MoviePosterResolver posterResolver) : IPosterImageLoader
{
    private const int DecodePixelWidth = 500;

    public Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movie);

        var poster = posterResolver.Resolve(movie);
        return Task.Run(() => PosterImages.Load(poster, DecodePixelWidth), cancellationToken);
    }
}

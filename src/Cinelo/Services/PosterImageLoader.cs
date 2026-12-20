using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cinelo.Core.Configuration;
using Cinelo.Core.Movies;

namespace Cinelo.Services;

public sealed class PosterImageLoader(CineloPaths paths) : IPosterImageLoader
{
    private const int DecodePixelWidth = 500;

    public Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movie);

        if (movie.PosterFileName is null)
        {
            return Task.FromResult<ImageSource?>(null);
        }

        var path = Path.Combine(paths.PostersDirectory, movie.PosterFileName);

        return Task.Run<ImageSource?>(
            () =>
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                try
                {
                    using var stream = File.OpenRead(path);
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth = DecodePixelWidth;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    return image;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or FileFormatException)
                {
                    return null;
                }
            },
            cancellationToken);
    }
}

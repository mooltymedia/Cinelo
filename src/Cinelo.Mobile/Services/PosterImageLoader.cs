using Cinelo.Core.Movies;

namespace Cinelo.Services;

public sealed class PosterImageLoader(MoviePosterResolver posterResolver) : IPosterImageLoader
{
    public Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movie);

        return Task.Run(
            () =>
            {
                var poster = posterResolver.Resolve(movie);
                var source = Load(poster);
                if (source is FileImageSource file)
                {
                    PosterColors.Learn(source, file.File, () => File.OpenRead(file.File));
                }
                else if (source is not null)
                {
                    PosterColors.Learn(source, poster.EmbeddedName!, () => EmbeddedPosters.Open(poster.EmbeddedName!));
                }

                return source;
            },
            cancellationToken);
    }

    public static ImageSource? Load(MoviePoster poster)
    {
        ArgumentNullException.ThrowIfNull(poster);

        if (poster.FilePath is not null && File.Exists(poster.FilePath))
        {
            return ImageSource.FromFile(poster.FilePath);
        }

        return poster.EmbeddedName is { } name ? ImageSource.FromStream(() => EmbeddedPosters.Open(name)) : null;
    }
}

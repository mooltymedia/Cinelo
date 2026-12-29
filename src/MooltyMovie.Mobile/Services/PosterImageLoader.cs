using MooltyMovie.Core.Movies;

namespace MooltyMovie.Services;

public sealed class PosterImageLoader : IPosterImageLoader
{
    public Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movie);

        return Task.Run(
            () =>
            {
                var name = EmbeddedPosters.Find(movie.CatalogId);
                var source = Load(name);
                if (source is not null)
                {
                    PosterColors.Learn(source, name!, () => EmbeddedPosters.Open(name!));
                }

                return source;
            },
            cancellationToken);
    }

    public static ImageSource? Load(string? name) =>
        name is null ? null : ImageSource.FromStream(() => EmbeddedPosters.Open(name));
}

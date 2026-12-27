using System.Reflection;
using Cinelo.Core.Localization;
using Cinelo.Core.Movies;

namespace Cinelo.Services;

public sealed class PosterImageLoader(MoviePosterResolver posterResolver) : IPosterImageLoader
{
    private static readonly Assembly _assembly = typeof(PosterImageLoader).Assembly;

    public Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movie);

        return Task.Run(
            () =>
            {
                var source = Load(posterResolver.Resolve(movie));
                if (source is FileImageSource file)
                {
                    PosterColors.Learn(file.File);
                }

                return source;
            },
            cancellationToken);
    }

    public static ImageSource? Load(MoviePoster poster)
    {
        ArgumentNullException.ThrowIfNull(poster);

        return poster.FilePath is not null && File.Exists(poster.FilePath)
            ? ImageSource.FromFile(poster.FilePath)
            : LoadDrawn(poster.Artwork?.CatalogId);
    }

    private static ImageSource? LoadDrawn(string? catalogId)
    {
        var name = new[] { $"posters/{TextFormat.Language.Code}/{catalogId}.jpg", $"posters/{catalogId}.jpg" }
            .FirstOrDefault(candidate => _assembly.GetManifestResourceInfo(candidate) is not null);
        return name is null ? null : ImageSource.FromStream(() => _assembly.GetManifestResourceStream(name)!);
    }
}

using System.Reflection;
using Cinelo.Core.Localization;
using Cinelo.Core.Movies;

namespace Cinelo.Services;

public sealed class DrawnPosterLoader : IPosterImageLoader
{
    private static readonly Assembly _assembly = typeof(DrawnPosterLoader).Assembly;

    public Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default) =>
        Task.FromResult(Load(movie.CatalogId));

    public static ImageSource? Load(string? catalogId)
    {
        var name = new[] { $"posters/{TextFormat.Language.Code}/{catalogId}.jpg", $"posters/{catalogId}.jpg" }
            .FirstOrDefault(candidate => _assembly.GetManifestResourceInfo(candidate) is not null);
        return name is null ? null : ImageSource.FromStream(() => _assembly.GetManifestResourceStream(name)!);
    }
}

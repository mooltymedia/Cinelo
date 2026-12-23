using Cinelo.Core.Localization;
using Cinelo.Core.Movies;

namespace Cinelo.Core.Catalog;

public static class CatalogTitles
{
    private static readonly Lazy<IReadOnlyDictionary<string, CatalogMovie>> _translatedMovies = new(() =>
        MovieCatalog.LoadEmbedded()
            .Where(movie => movie.EnglishTitle is not null)
            .ToDictionary(movie => movie.Id, StringComparer.Ordinal));

    public static string? English(string? catalogId) =>
        catalogId is null ? null : _translatedMovies.Value.GetValueOrDefault(catalogId)?.EnglishTitle;

    public static string Display(Movie movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        if (TextFormat.Language.Code != AppLanguages.English
            || movie.CatalogId is null
            || !_translatedMovies.Value.TryGetValue(movie.CatalogId, out var entry))
        {
            return movie.Title;
        }

        return MovieTitleKey.Create(movie.Title, null) == MovieTitleKey.Create(entry.Title, null)
            ? entry.EnglishTitle!
            : movie.Title;
    }
}

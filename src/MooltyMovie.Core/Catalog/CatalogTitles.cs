using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Catalog;

public static class CatalogTitles
{
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> _titles = new(() =>
        MovieCatalog.LoadEmbedded().ToDictionary(movie => movie.Id, movie => movie.Titles, StringComparer.Ordinal));

    public static string Display(Movie movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        return TextFormat.Language.Code != AppLanguages.French
            && _titles.Value.TryGetValue(movie.CatalogId, out var titles)
            && titles.TryGetValue(TextFormat.Language.Code, out var title)
                ? title
                : movie.Title;
    }
}

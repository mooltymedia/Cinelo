using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Catalog;

public static class CatalogTitles
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> _englishTitles = new(() =>
        MovieCatalog.LoadEmbedded()
            .Where(movie => movie.EnglishTitle is not null)
            .ToDictionary(movie => movie.Id, movie => movie.EnglishTitle!, StringComparer.Ordinal));

    public static string Display(Movie movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        return TextFormat.Language.Code == AppLanguages.English
            ? _englishTitles.Value.GetValueOrDefault(movie.CatalogId, movie.Title)
            : movie.Title;
    }
}

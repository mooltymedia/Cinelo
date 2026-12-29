using MooltyMovie.Core.Localization;

namespace MooltyMovie.Core.Catalog;

public sealed record CatalogMovie(
    string Id,
    IReadOnlyDictionary<string, string> Titles,
    string? OriginalTitle,
    int ReleaseYear,
    int? RuntimeMinutes,
    string? Director,
    IReadOnlyList<string> Countries,
    string Region,
    IReadOnlyList<string> Themes)
{
    public string Title => Titles[AppLanguages.French];
}

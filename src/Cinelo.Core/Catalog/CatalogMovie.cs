namespace Cinelo.Core.Catalog;

public sealed record CatalogMovie(
    string Id,
    int? TmdbId,
    string Title,
    string? OriginalTitle,
    int ReleaseYear,
    int? RuntimeMinutes,
    string? Director,
    IReadOnlyList<string> Countries,
    string Region,
    IReadOnlyList<string> Themes,
    string? EnglishTitle = null)
{
    public string ThemesText => string.Join(',', Themes);
}

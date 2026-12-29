using System.Text.Json;
using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Localization;

namespace MooltyMovie.Tests.Catalog;

public sealed class MovieCatalogTests
{
    private const int MinimumMoviesPerTheme = 30;

    private readonly IReadOnlyList<CatalogMovie> _catalog = MovieCatalog.LoadEmbedded();

    [Fact]
    public void PosterNumbers_CoverTheWholeCatalog()
    {
        var numbers = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(FindPosterNumbers()))!;

        Assert.Equal(_catalog.Select(movie => movie.Id).Order(StringComparer.Ordinal), numbers.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(numbers.Count, numbers.Values.Distinct().Count());
    }

    [Fact]
    public void LoadEmbedded_ReturnsCompleteMoviesWithUniqueIds()
    {
        Assert.Equal(507, _catalog.Count);
        Assert.Equal(_catalog.Count, _catalog.Select(movie => movie.Id).Distinct().Count());
        Assert.All(_catalog, movie =>
        {
            Assert.All(AppLanguages.All, language => Assert.False(string.IsNullOrWhiteSpace(movie.Titles[language.Code])));
            Assert.True(movie.Region is "WORLD" or "FR" or "GB" or "US");
            Assert.InRange(movie.RuntimeMinutes ?? 0, 10, 299);
            Assert.False(string.IsNullOrWhiteSpace(movie.Director));
            Assert.InRange(movie.ReleaseYear, 1900, 2100);
            Assert.NotEmpty(movie.Countries);
            Assert.All(movie.Themes, theme => Assert.Contains(theme, CatalogThemes.All));
        });
    }

    [Fact]
    public void LoadEmbedded_HasEnoughMoviesForEachTheme()
    {
        Assert.All(CatalogThemes.All, theme =>
            Assert.True(_catalog.Count(movie => movie.Themes.Contains(theme)) >= MinimumMoviesPerTheme, theme));
    }

    private static string FindPosterNumbers()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "installer", "posters.json")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory.FullName, "installer", "posters.json");
    }
}

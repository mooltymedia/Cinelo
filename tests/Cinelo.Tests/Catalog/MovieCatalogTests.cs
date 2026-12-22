using Cinelo.Core.Catalog;

namespace Cinelo.Tests.Catalog;

public sealed class MovieCatalogTests
{
    private const int MinimumMoviesPerTheme = 40;

    private readonly IReadOnlyList<CatalogMovie> _catalog = MovieCatalog.LoadEmbedded();

    [Fact]
    public void LoadEmbedded_ReturnsCompleteMoviesWithUniqueIds()
    {
        Assert.Equal(302, _catalog.Count);
        Assert.Equal(_catalog.Count, _catalog.Select(movie => movie.Id).Distinct().Count());
        Assert.Equal(_catalog.Count, _catalog.Select(movie => movie.TmdbId).Distinct().Count());
        Assert.All(_catalog, movie =>
        {
            Assert.False(string.IsNullOrWhiteSpace(movie.Title));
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
}

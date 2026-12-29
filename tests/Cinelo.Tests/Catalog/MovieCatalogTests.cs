using Cinelo.Core.Catalog;

namespace Cinelo.Tests.Catalog;

public sealed class MovieCatalogTests
{
    private const int MinimumMoviesPerTheme = 30;

    private readonly IReadOnlyList<CatalogMovie> _catalog = MovieCatalog.LoadEmbedded();

    [Fact]
    public void LoadEmbedded_ContainsNoWithdrawnMovie()
    {
        Assert.Equal((10, 10), (WithdrawnMovies.CatalogIds.Distinct().Count(), WithdrawnMovies.TmdbIds.Distinct().Count()));
        Assert.DoesNotContain(_catalog, movie =>
            WithdrawnMovies.CatalogIds.Contains(movie.Id) || (movie.TmdbId is { } tmdbId && WithdrawnMovies.TmdbIds.Contains(tmdbId)));
    }

    [Fact]
    public void LoadEmbedded_ReturnsCompleteMoviesWithUniqueIds()
    {
        Assert.Equal(292, _catalog.Count);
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

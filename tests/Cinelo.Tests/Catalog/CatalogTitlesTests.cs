using Cinelo.Core.Catalog;
using Cinelo.Core.Localization;
using Cinelo.Core.Movies;
using Cinelo.Core.Ranking;
using Cinelo.Tests.Localization;

namespace Cinelo.Tests.Catalog;

[Collection(LanguageTests.Name)]
public sealed class CatalogTitlesTests : IDisposable
{
    public void Dispose() => TextFormat.Use(AppLanguages.All[0]);

    [Fact]
    public void DisplayTitle_InFrench_KeepsStoredTitle()
    {
        Use(AppLanguages.French);

        Assert.Equal("Les Dents de la mer", Jaws("Les Dents de la mer").DisplayTitle);
    }

    [Theory]
    [InlineData("Les Dents de la mer", "Jaws")]
    [InlineData("les dents de la mer", "Jaws")]
    [InlineData("Mon titre à moi", "Mon titre à moi")]
    public void DisplayTitle_InEnglish_TranslatesOnlyTheCatalogTitle(string storedTitle, string expected)
    {
        Use(AppLanguages.English);

        Assert.Equal(expected, Jaws(storedTitle).DisplayTitle);
    }

    [Fact]
    public void DisplayTitle_WithoutCatalogEntry_KeepsStoredTitle()
    {
        Use(AppLanguages.English);

        Assert.Equal("Les Dents de la mer", new Movie { Title = "Les Dents de la mer" }.DisplayTitle);
    }

    [Fact]
    public void Ranking_InEnglish_SortsByDisplayedTitle()
    {
        Use(AppLanguages.English);
        var other = new Movie { Id = 2, Title = "Kung Fu Panda" };

        var titles = RankingBuilder.Build([other, Jaws("Les Dents de la mer")]).Select(entry => entry.Movie.DisplayTitle);

        Assert.Equal(["Jaws", "Kung Fu Panda"], titles);
    }

    [Fact]
    public void Catalog_OnlyParasiteKeepsItsTitleWithoutTranslation()
    {
        var missing = MovieCatalog.LoadEmbedded()
            .Where(movie => !movie.Countries.Contains("FR")
                && movie.EnglishTitle is null
                && movie.OriginalTitle is not null
                && MovieTitleKey.Create(movie.Title, null) != MovieTitleKey.Create(movie.OriginalTitle, null))
            .Select(movie => movie.Title);

        Assert.Equal(["Parasite"], missing);
    }

    private static void Use(string code) => TextFormat.Use(AppLanguages.All.Single(language => language.Code == code));

    private static Movie Jaws(string title) => new() { Id = 1, CatalogId = "Q189505", Title = title, ReleaseYear = 1975 };
}

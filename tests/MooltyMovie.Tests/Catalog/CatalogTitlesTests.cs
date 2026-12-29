using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Ranking;
using MooltyMovie.Tests.Localization;

namespace MooltyMovie.Tests.Catalog;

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
    [InlineData(AppLanguages.English, "Jaws")]
    [InlineData(AppLanguages.Spanish, "Tiburón")]
    [InlineData(AppLanguages.Portuguese, "Tubarão")]
    [InlineData(AppLanguages.German, "Der weiße Hai")]
    [InlineData(AppLanguages.Italian, "Lo squalo")]
    public void DisplayTitle_InAnotherLanguage_TranslatesTheCatalogTitle(string language, string expected)
    {
        Use(language);

        Assert.Equal(expected, Jaws("Les Dents de la mer").DisplayTitle);
    }

    [Fact]
    public void DisplayTitle_WithoutCatalogEntry_KeepsStoredTitle()
    {
        Use(AppLanguages.English);

        Assert.Equal("Les Dents de la mer", new Movie { CatalogId = "Q999999999", Title = "Les Dents de la mer" }.DisplayTitle);
    }

    [Fact]
    public void Ranking_InEnglish_SortsByDisplayedTitle()
    {
        Use(AppLanguages.English);
        var other = new Movie { Id = 2, CatalogId = "Q999999999", Title = "Kung Fu Panda" };

        var titles = RankingBuilder.Build([other, Jaws("Les Dents de la mer")]).Select(entry => entry.Movie.DisplayTitle);

        Assert.Equal(["Jaws", "Kung Fu Panda"], titles);
    }

    private static void Use(string code) => TextFormat.Use(AppLanguages.All.Single(language => language.Code == code));

    private static Movie Jaws(string title) => new() { Id = 1, CatalogId = "Q189505", Title = title, ReleaseYear = 1975 };
}

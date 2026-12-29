using MooltyMovie.Core.Localization;

namespace MooltyMovie.Tests.Localization;

[Collection(LanguageTests.Name)]
public sealed class TextFormatTests : IDisposable
{
    public void Dispose() => TextFormat.Use(AppLanguages.All[0]);

    [Theory]
    [InlineData("fr", 0, "0 duel")]
    [InlineData("fr", 1, "1 duel")]
    [InlineData("fr", 2, "2 duels")]
    [InlineData("fr", 3327, "3\u202F327 duels")]
    [InlineData("en", 0, "0 duels")]
    [InlineData("pt", 0, "0 duelo")]
    [InlineData("es", 0, "0 duelos")]
    [InlineData("de", 3327, "3.327 Duelle")]
    [InlineData("it", 1, "1 duello")]
    [InlineData("en", 1, "1 duel")]
    [InlineData("en", 3327, "3,327 duels")]
    public void Count_FollowsTheLanguage(string language, int count, string expected)
    {
        Use(language);

        Assert.Equal(expected, TextFormat.Count(count, Strings.Count_Duels_One, Strings.Count_Duels_Other));
    }

    [Theory]
    [InlineData("fr", 1, "1er")]
    [InlineData("fr", 2, "2e")]
    [InlineData("fr", 21, "21e")]
    [InlineData("es", 1, "1.º")]
    [InlineData("pt", 2, "2º")]
    [InlineData("de", 2, "2.")]
    [InlineData("it", 3, "3º")]
    [InlineData("en", 1, "1st")]
    [InlineData("en", 2, "2nd")]
    [InlineData("en", 3, "3rd")]
    [InlineData("en", 4, "4th")]
    [InlineData("en", 11, "11th")]
    [InlineData("en", 12, "12th")]
    [InlineData("en", 13, "13th")]
    [InlineData("en", 21, "21st")]
    [InlineData("en", 102, "102nd")]
    [InlineData("en", 111, "111th")]
    public void Ordinal_FollowsTheLanguage(string language, int rank, string expected)
    {
        Use(language);

        Assert.Equal(expected, TextFormat.Ordinal(rank));
    }

    [Theory]
    [InlineData(1, "1 place")]
    [InlineData(4, "4 places")]
    public void Places_ChoosesThePlural(int count, string expected) => Assert.Equal(expected, TextFormat.Places(count));

    [Theory]
    [InlineData(12.4, "+12")]
    [InlineData(-0.4, "+0")]
    [InlineData(-7.6, "−8")]
    public void Change_ShowsTheSign(double change, string expected) => Assert.Equal(expected, TextFormat.Change(change));

    [Theory]
    [InlineData("fr", "5 V · 2 D")]
    [InlineData("en", "5 W · 2 L")]
    public void Record_ShowsWinsAndLosses(string language, string expected)
    {
        Use(language);

        Assert.Equal(expected, TextFormat.Record(5, 2));
    }

    private static void Use(string language) => TextFormat.Use(AppLanguages.All.Single(item => item.Code == language));
}

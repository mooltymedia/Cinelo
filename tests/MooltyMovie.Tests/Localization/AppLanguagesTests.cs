using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using MooltyMovie.Core.Localization;

namespace MooltyMovie.Tests.Localization;

public sealed partial class AppLanguagesTests
{
    [Theory]
    [InlineData("", false, "fr-FR", "fr")]
    [InlineData("", false, "fr-CA", "fr")]
    [InlineData("", false, "en-GB", "en")]
    [InlineData("", false, "de-DE", "en")]
    [InlineData(null, true, "en-US", "fr")]
    [InlineData("en", true, "fr-FR", "en")]
    [InlineData("fr", false, "en-US", "fr")]
    [InlineData("xx", false, "fr-FR", "fr")]
    public void Resolve_PrefersTheSettingThenExistingDataThenWindows(string? setting, bool hasExistingData, string systemCulture, string expected) =>
        Assert.Equal(expected, AppLanguages.Resolve(setting, hasExistingData, CultureInfo.GetCultureInfo(systemCulture)).Code);

    [Fact]
    public void English_HasEveryTextWithTheSamePlaceholders()
    {
        var french = ReadTexts(CultureInfo.InvariantCulture);
        var english = ReadTexts(CultureInfo.GetCultureInfo("en"));

        Assert.Equal(french.Keys.Order(), english.Keys.Order());
        Assert.All(french, text => Assert.Equal(Placeholders(text.Value), Placeholders(english[text.Key])));
    }

    private static Dictionary<string, string> ReadTexts(CultureInfo culture) =>
        Strings.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);

    private static IEnumerable<string> Placeholders(string text) =>
        PlaceholderRegex().Matches(text).Select(match => match.Value).Distinct().Order();

    [GeneratedRegex(@"\{\d+")]
    private static partial Regex PlaceholderRegex();
}

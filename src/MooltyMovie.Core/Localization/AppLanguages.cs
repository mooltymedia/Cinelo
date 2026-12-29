using System.Globalization;

namespace MooltyMovie.Core.Localization;

public static class AppLanguages
{
    public const string French = "fr";
    public const string English = "en";

    public static IReadOnlyList<AppLanguage> All { get; } =
    [
        new(French, "Français", "fr-FR"),
        new(English, "English", "en-US"),
    ];

    public static AppLanguage Resolve(string? language, bool hasExistingData, CultureInfo systemCulture)
    {
        ArgumentNullException.ThrowIfNull(systemCulture);

        return Find(language)
            ?? (hasExistingData ? Find(French) : Find(systemCulture.TwoLetterISOLanguageName))
            ?? Find(English)!;
    }

    public static AppLanguage FromCode(string? code) => Find(code) ?? Find(French)!;

    private static AppLanguage? Find(string? code) =>
        All.FirstOrDefault(language => string.Equals(language.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));
}

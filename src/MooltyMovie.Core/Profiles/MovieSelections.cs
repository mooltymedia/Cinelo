using MooltyMovie.Core.Localization;

namespace MooltyMovie.Core.Profiles;

public static class MovieSelections
{
    public static IReadOnlyList<MovieSelection> All { get; } = [MovieSelection.World, MovieSelection.French, MovieSelection.English];

    public static MovieSelection ForLanguage(AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);

        return language.Code switch
        {
            AppLanguages.French => MovieSelection.French,
            AppLanguages.English => MovieSelection.English,
            _ => MovieSelection.World,
        };
    }

    public static string DisplayName(MovieSelection selection) => selection switch
    {
        MovieSelection.French => Strings.Selection_French,
        MovieSelection.English => Strings.Selection_English,
        _ => Strings.Selection_World,
    };

    public static string Description(MovieSelection selection) => selection switch
    {
        MovieSelection.French => Strings.Selection_FrenchHint,
        MovieSelection.English => Strings.Selection_EnglishHint,
        _ => Strings.Selection_WorldHint,
    };

    public static string ToCode(MovieSelection selection) => selection switch
    {
        MovieSelection.French => "french",
        MovieSelection.English => "english",
        _ => "world",
    };

    public static MovieSelection? FromCode(string? code) => code switch
    {
        "world" => MovieSelection.World,
        "french" => MovieSelection.French,
        "english" => MovieSelection.English,
        _ => null,
    };

    public static IReadOnlyList<string> Regions(MovieSelection selection) => selection switch
    {
        MovieSelection.French => ["WORLD", "FR"],
        MovieSelection.English => ["WORLD", "GB", "US"],
        _ => ["WORLD"],
    };
}

using System.Globalization;

namespace MooltyMovie.Core.Localization;

public static class TextFormat
{
    static TextFormat() => Use(AppLanguages.All[0]);

    public static AppLanguage Language { get; private set; } = AppLanguages.All[0];

    public static CultureInfo Culture { get; private set; } = CultureInfo.InvariantCulture;

    public static void Use(AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);

        Language = language;
        Culture = CultureInfo.GetCultureInfo(language.CultureName);
        Strings.Culture = Culture;
    }

    public static string Fill(string template, params object?[] values) => string.Format(Culture, template, values);

    public static string Count(int count, string singular, string plural) =>
        Fill(IsSingular(count) ? singular : plural, count);

    public static string Ordinal(int rank) => Fill(OrdinalTemplate(rank), rank);

    public static string Places(int count) => Count(count, Strings.Count_Places_One, Strings.Count_Places_Other);

    public static string Record(int winCount, int lossCount) => Fill(Strings.Stats_Record_Format, winCount, lossCount);

    public static string Change(double change)
    {
        var rounded = Math.Round(change);
        return Fill(rounded >= 0 ? Strings.Format_Gain : Strings.Format_Loss, Math.Abs(rounded));
    }

    private static bool IsSingular(int count) => count == 1 || (count == 0 && Language.Code is AppLanguages.French or AppLanguages.Portuguese);

    private static string OrdinalTemplate(int rank)
    {
        if (Language.Code != AppLanguages.English)
        {
            return rank == 1 ? Strings.Format_Ordinal_First : Strings.Format_Ordinal_Other;
        }

        return (rank % 10, rank % 100) switch
        {
            (1, not 11) => Strings.Format_Ordinal_First,
            (2, not 12) => Strings.Format_Ordinal_Second,
            (3, not 13) => Strings.Format_Ordinal_Third,
            _ => Strings.Format_Ordinal_Other,
        };
    }
}

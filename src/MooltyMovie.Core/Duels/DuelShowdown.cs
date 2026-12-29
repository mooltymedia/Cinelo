using MooltyMovie.Core.Localization;

namespace MooltyMovie.Core.Duels;

public enum DuelShowdown
{
    None,
    Top100,
    Top50,
    Top20,
    Top10,
}

public static class DuelShowdowns
{
    public const int RankedMoviesPerPlace = 4;

    public static DuelShowdown From(int? leftRank, int? rightRank, int rankedCount)
    {
        if (leftRank is not { } left || rightRank is not { } right)
        {
            return DuelShowdown.None;
        }

        var (showdown, size) = Math.Max(left, right) switch
        {
            <= 10 => (DuelShowdown.Top10, 10),
            <= 20 => (DuelShowdown.Top20, 20),
            <= 50 => (DuelShowdown.Top50, 50),
            <= 100 => (DuelShowdown.Top100, 100),
            _ => (DuelShowdown.None, 0),
        };

        return size * RankedMoviesPerPlace <= rankedCount ? showdown : DuelShowdown.None;
    }

    public static string Title(DuelShowdown showdown) => showdown switch
    {
        DuelShowdown.Top10 => Strings.Showdown_Top10_Title,
        DuelShowdown.Top20 => Strings.Showdown_Top20_Title,
        DuelShowdown.Top50 => Strings.Showdown_Top50_Title,
        DuelShowdown.Top100 => Strings.Showdown_Top100_Title,
        _ => string.Empty,
    };

    public static string Subtitle(DuelShowdown showdown) => showdown switch
    {
        DuelShowdown.Top10 => Strings.Showdown_Top10_Subtitle,
        DuelShowdown.Top20 => Strings.Showdown_Top20_Subtitle,
        DuelShowdown.Top50 => Strings.Showdown_Top50_Subtitle,
        DuelShowdown.Top100 => Strings.Showdown_Top100_Subtitle,
        _ => string.Empty,
    };
}

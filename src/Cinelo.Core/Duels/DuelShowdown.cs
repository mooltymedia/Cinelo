namespace Cinelo.Core.Duels;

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
        DuelShowdown.Top10 => "DUEL AU SOMMET",
        DuelShowdown.Top20 => "CHOC DU TOP 20",
        DuelShowdown.Top50 => "CHOC DU TOP 50",
        DuelShowdown.Top100 => "CHOC DU TOP 100",
        _ => string.Empty,
    };

    public static string Subtitle(DuelShowdown showdown) => showdown switch
    {
        DuelShowdown.Top10 => "Deux films du top 10",
        DuelShowdown.Top20 => "Deux films du top 20",
        DuelShowdown.Top50 => "Deux films du top 50",
        DuelShowdown.Top100 => "Deux films du top 100",
        _ => string.Empty,
    };
}

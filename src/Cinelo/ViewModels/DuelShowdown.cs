namespace Cinelo.ViewModels;

public enum DuelShowdown
{
    None,
    Top50,
    Top20,
    Top10,
}

public static class DuelShowdowns
{
    public static DuelShowdown From(int? leftRank, int? rightRank)
    {
        if (leftRank is not { } left || rightRank is not { } right)
        {
            return DuelShowdown.None;
        }

        return Math.Max(left, right) switch
        {
            <= 10 => DuelShowdown.Top10,
            <= 20 => DuelShowdown.Top20,
            <= 50 => DuelShowdown.Top50,
            _ => DuelShowdown.None,
        };
    }

    public static string Title(DuelShowdown showdown) => showdown switch
    {
        DuelShowdown.Top10 => "CHOC DES TITANS",
        DuelShowdown.Top20 => "CHOC DU TOP 20",
        DuelShowdown.Top50 => "CHOC DU TOP 50",
        _ => string.Empty,
    };

    public static string Subtitle(DuelShowdown showdown) => showdown switch
    {
        DuelShowdown.Top10 => "Deux films du top 10",
        DuelShowdown.Top20 => "Deux films du top 20",
        DuelShowdown.Top50 => "Deux films du top 50",
        _ => string.Empty,
    };
}

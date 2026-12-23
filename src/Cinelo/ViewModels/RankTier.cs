using Cinelo.Core.Ranking;

namespace Cinelo.ViewModels;

public enum RankTier
{
    None,
    Gold,
    Silver,
    Bronze,
    Top10,
    Top20,
    Top50,
    Other,
}

public static class RankTiers
{
    public static RankTier From(RankingEntry entry) => entry.Rank switch
    {
        null => RankTier.None,
        <= 3 when !entry.HasMedal => RankTier.Top10,
        1 => RankTier.Gold,
        2 => RankTier.Silver,
        3 => RankTier.Bronze,
        <= 10 => RankTier.Top10,
        <= 20 => RankTier.Top20,
        <= 50 => RankTier.Top50,
        _ => RankTier.Other,
    };

    public static string? SectionTitle(RankTier tier) => tier switch
    {
        RankTier.Top10 => "Top 10",
        RankTier.Top20 => "Top 20",
        RankTier.Top50 => "Top 50",
        RankTier.Other => "Au-delà du top 50",
        _ => null,
    };

    public static string? Label(RankTier tier) => tier switch
    {
        RankTier.Gold => "Médaille d'or",
        RankTier.Silver => "Médaille d'argent",
        RankTier.Bronze => "Médaille de bronze",
        RankTier.Top10 => "Top 10",
        RankTier.Top20 => "Top 20",
        RankTier.Top50 => "Top 50",
        _ => null,
    };
}

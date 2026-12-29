using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Ranking;

namespace MooltyMovie.ViewModels;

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

    public static RankTier From(int rank) => rank switch
    {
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
        RankTier.Top10 => Strings.Tier_Top10,
        RankTier.Top20 => Strings.Tier_Top20,
        RankTier.Top50 => Strings.Tier_Top50,
        RankTier.Other => Strings.Tier_Other,
        _ => null,
    };

    public static string? Label(RankTier tier) => tier switch
    {
        RankTier.Gold => Strings.Tier_Gold,
        RankTier.Silver => Strings.Tier_Silver,
        RankTier.Bronze => Strings.Tier_Bronze,
        RankTier.Top10 => Strings.Tier_Top10,
        RankTier.Top20 => Strings.Tier_Top20,
        RankTier.Top50 => Strings.Tier_Top50,
        _ => null,
    };
}

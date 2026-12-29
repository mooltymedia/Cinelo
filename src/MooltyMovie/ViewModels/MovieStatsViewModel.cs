using System.Globalization;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Ranking;

namespace MooltyMovie.ViewModels;

public sealed class MovieStatsViewModel(RankingEntry entry, double? winChance)
{
    public string RankText => entry.Rank is { } rank ? TextFormat.Ordinal(rank) : "–";

    public RankTier Tier => RankTiers.From(entry);

    public string? TierLabel => RankTiers.Label(Tier);

    public string EloText => entry.IsRanked
        ? entry.Movie.EloRating.ToString("0", CultureInfo.InvariantCulture)
        : "–";

    public string RecordText => entry.Movie.WinCount + entry.LossCount == 0
        ? "–"
        : TextFormat.Record(entry.Movie.WinCount, entry.LossCount);

    public double? WinChance { get; } = winChance;

    public bool IsFavorite => WinChance is { } chance && Math.Round(chance * 100) > 50;

    public string ChancePercentText => WinChance is { } chance ? TextFormat.Fill(Strings.Format_Percent, chance) : "–";

    public bool IsUndefeated => entry.Movie.DuelCount > 0 && entry.LossCount == 0;

    public string WinsShortText => TextFormat.Fill(Strings.Stats_WinsShort, entry.Movie.WinCount);

    public string WinsText => TextFormat.Count(entry.Movie.WinCount, Strings.Count_Wins_One, Strings.Count_Wins_Other);
}

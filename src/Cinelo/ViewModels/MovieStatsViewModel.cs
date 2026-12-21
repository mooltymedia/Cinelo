using System.Globalization;
using Cinelo.Core.Ranking;

namespace Cinelo.ViewModels;

public sealed class MovieStatsViewModel(RankingEntry entry, double? winChance)
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public string RankText => entry.Rank is { } rank ? FrenchFormat.Ordinal(rank) : "–";

    public RankTier Tier => RankTiers.From(entry.Rank);

    public string? TierLabel => RankTiers.Label(Tier);

    public string EloText => entry.IsRanked
        ? entry.Movie.EloRating.ToString("0", CultureInfo.InvariantCulture)
        : "–";

    public string RecordText => entry.Movie.WinCount + entry.LossCount == 0
        ? "–"
        : FrenchFormat.Record(entry.Movie.WinCount, entry.LossCount);

    public double? WinChance { get; } = winChance;

    public bool IsFavorite => WinChance is { } chance && Math.Round(chance * 100) > 50;

    public string ChancePercentText => WinChance is { } chance ? chance.ToString("0 %", French) : "–";

    public bool IsUndefeated => entry.Movie.DuelCount > 0 && entry.LossCount == 0;

    public string WinsShortText => string.Create(CultureInfo.InvariantCulture, $"{entry.Movie.WinCount} V");

    public string WinsText => FrenchFormat.Count(entry.Movie.WinCount, "victoire", "victoires");
}

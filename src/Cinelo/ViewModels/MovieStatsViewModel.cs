using System.Globalization;
using Cinelo.Core.Ranking;

namespace Cinelo.ViewModels;

public sealed class MovieStatsViewModel(RankingEntry entry, double? winChance)
{
    public const double FavoriteThreshold = 0.55;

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

    public bool HasChance => WinChance is not null;

    public bool IsFavorite => WinChance >= FavoriteThreshold;

    public bool IsBalanced => WinChance > 1 - FavoriteThreshold && WinChance < FavoriteThreshold;

    public string ChanceText
    {
        get
        {
            if (WinChance is not { } chance)
            {
                return string.Empty;
            }

            var percent = chance.ToString("0 %", French);
            return IsFavorite ? $"Favori · {percent}"
                : IsBalanced ? $"Duel serré · {percent}"
                : $"{percent} de chances";
        }
    }

    public bool IsUndefeated => entry.Movie.DuelCount > 0 && entry.LossCount == 0;

    public string UndefeatedText => $"Invaincu · {FrenchFormat.Count(entry.Movie.WinCount, "victoire", "victoires")}";
}

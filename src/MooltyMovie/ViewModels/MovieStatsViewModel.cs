using System.Globalization;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Players;
using MooltyMovie.Core.Ranking;

namespace MooltyMovie.ViewModels;

public sealed class MovieStatsViewModel(RankingEntry entry, double? winChance, PlayerRank? players = null)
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

    public bool HasPlayersRank => players is not null;

    public string PlayersText => players is null ? string.Empty : TextFormat.Fill(Strings.Players_Badge, TextFormat.Ordinal(players.Rank));

    public string ChancePercentText => WinChance is { } chance ? TextFormat.Fill(Strings.Format_Percent, chance) : "–";
}

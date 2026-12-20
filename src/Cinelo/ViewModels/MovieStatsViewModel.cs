using System.Globalization;
using Cinelo.Core.Ranking;

namespace Cinelo.ViewModels;

public sealed class MovieStatsViewModel(RankingEntry entry)
{
    public string RankText => entry.Rank is { } rank ? FrenchFormat.Ordinal(rank) : "–";

    public string EloText => entry.IsRanked
        ? entry.Movie.EloRating.ToString("0", CultureInfo.InvariantCulture)
        : "–";

    public string RecordText => entry.Movie.WinCount + entry.LossCount == 0
        ? "–"
        : FrenchFormat.Record(entry.Movie.WinCount, entry.LossCount);
}

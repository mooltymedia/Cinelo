using Cinelo.Core.Duels;
using Cinelo.Core.Movies;

namespace Cinelo.Core.Ranking;

public sealed record RankingEntry(int? Rank, Movie Movie)
{
    public bool IsRanked => Rank is not null;

    public bool IsExcluded => Movie.IsExcluded;

    public int LossCount => Movie.DuelCount - Movie.WinCount;

    public double? WinRate => Movie.DuelCount == 0 ? null : (double)Movie.WinCount / Movie.DuelCount;

    public bool IsProvisional => Movie.DuelCount is > 0 and < EloCalculator.PlacementDuelCount;
}

using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Ranking;

public sealed record RankingEntry(int? Rank, Movie Movie)
{
    public bool IsRanked => Rank is not null;

    public bool HasMedal => Rank is <= 3 && Movie.WinCount > 0;

    public bool IsExcluded => Movie.IsExcluded;

    public int LossCount => Movie.DuelCount - Movie.WinCount;

    public double? WinRate => Movie.DuelCount == 0 ? null : (double)Movie.WinCount / Movie.DuelCount;
}

using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Duels;

public sealed record DuelPair(Movie Left, Movie Right);

public sealed record DuelResult(DuelPair Pair, DuelOutcome Outcome, double LeftEloAfter, double RightEloAfter)
{
    public double LeftEloChange => LeftEloAfter - Pair.Left.EloRating;

    public double RightEloChange => RightEloAfter - Pair.Right.EloRating;
}

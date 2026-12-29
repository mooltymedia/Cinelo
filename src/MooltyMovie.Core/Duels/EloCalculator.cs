namespace MooltyMovie.Core.Duels;

public static class EloCalculator
{
    public const int PlacementDuelCount = 10;
    public const int EstablishedDuelCount = 30;

    public static double KFactor(int duelCount) => duelCount switch
    {
        < PlacementDuelCount => 40,
        < EstablishedDuelCount => 20,
        _ => 10,
    };

    public static double ExpectedScore(double rating, double opponentRating) =>
        1 / (1 + Math.Pow(10, (opponentRating - rating) / 400));

    public static (double LeftRating, double RightRating) Compute(
        double leftRating,
        int leftDuelCount,
        double rightRating,
        int rightDuelCount,
        DuelOutcome outcome)
    {
        if (outcome == DuelOutcome.Skipped)
        {
            return (leftRating, rightRating);
        }

        var leftScore = outcome == DuelOutcome.LeftWins ? 1.0 : 0.0;
        var leftExpected = ExpectedScore(leftRating, rightRating);

        var newLeftRating = leftRating + KFactor(leftDuelCount) * (leftScore - leftExpected);
        var newRightRating = rightRating + KFactor(rightDuelCount) * (leftExpected - leftScore);

        return (newLeftRating, newRightRating);
    }
}

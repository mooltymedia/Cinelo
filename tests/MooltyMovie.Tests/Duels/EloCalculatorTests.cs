using MooltyMovie.Core.Duels;

namespace MooltyMovie.Tests.Duels;

public sealed class EloCalculatorTests
{
    [Theory]
    [InlineData(0, 40)]
    [InlineData(9, 40)]
    [InlineData(10, 20)]
    [InlineData(29, 20)]
    [InlineData(30, 10)]
    [InlineData(200, 10)]
    public void KFactor_DependsOnDuelCount(int duelCount, double expected) =>
        Assert.Equal(expected, EloCalculator.KFactor(duelCount));

    [Fact]
    public void ExpectedScore_ForEqualRatings_IsOneHalf() =>
        Assert.Equal(0.5, EloCalculator.ExpectedScore(1500, 1500), 10);

    [Fact]
    public void ExpectedScore_For400PointsAhead_IsTenToOne() =>
        Assert.Equal(10.0 / 11, EloCalculator.ExpectedScore(1900, 1500), 10);

    [Fact]
    public void Compute_BetweenNewMovies_MovesBothBy20()
    {
        var (left, right) = EloCalculator.Compute(1500, 0, 1500, 0, DuelOutcome.LeftWins);

        Assert.Equal(1520, left, 10);
        Assert.Equal(1480, right, 10);
    }

    [Fact]
    public void Compute_UsesEachMovieOwnKFactor()
    {
        var (left, right) = EloCalculator.Compute(1500, 50, 1500, 0, DuelOutcome.RightWins);

        Assert.Equal(1495, left, 10);
        Assert.Equal(1520, right, 10);
    }

    [Fact]
    public void Compute_WhenFavoriteWins_GainsLittle()
    {
        var (left, right) = EloCalculator.Compute(1900, 50, 1500, 50, DuelOutcome.LeftWins);

        Assert.InRange(left - 1900, 0.5, 1.5);
        Assert.InRange(1500 - right, 0.5, 1.5);
    }

    [Fact]
    public void Compute_WhenSkipped_ChangesNothing()
    {
        var (left, right) = EloCalculator.Compute(1600, 3, 1450, 12, DuelOutcome.Skipped);

        Assert.Equal(1600, left);
        Assert.Equal(1450, right);
    }
}

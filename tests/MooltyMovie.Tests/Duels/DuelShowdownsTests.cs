using MooltyMovie.Core.Duels;

namespace MooltyMovie.Tests.Duels;

public sealed class DuelShowdownsTests
{
    [Theory]
    [InlineData(4, 9, 155, DuelShowdown.Top10)]
    [InlineData(4, 18, 155, DuelShowdown.Top20)]
    [InlineData(4, 45, 155, DuelShowdown.None)]
    [InlineData(4, 90, 155, DuelShowdown.None)]
    [InlineData(4, 45, 200, DuelShowdown.Top50)]
    [InlineData(4, 90, 400, DuelShowdown.Top100)]
    [InlineData(4, 101, 1000, DuelShowdown.None)]
    [InlineData(1, 2, 39, DuelShowdown.None)]
    [InlineData(1, 2, 40, DuelShowdown.Top10)]
    public void From_KeepsOnlyTheTiersThatAreRareInTheRanking(int leftRank, int rightRank, int rankedCount, DuelShowdown expected)
    {
        Assert.Equal(expected, DuelShowdowns.From(leftRank, rightRank, rankedCount));
        Assert.Equal(expected, DuelShowdowns.From(rightRank, leftRank, rankedCount));
    }

    [Fact]
    public void From_IgnoresUnrankedMovies()
    {
        Assert.Equal(DuelShowdown.None, DuelShowdowns.From(null, 1, 500));
        Assert.Equal(DuelShowdown.None, DuelShowdowns.From(1, null, 500));
    }
}

using System.Text;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Players;

namespace MooltyMovie.Tests.Players;

public sealed class PlayersRankingTests
{
    [Fact]
    public void RankAmong_CountsOnlyTheMoviesOfTheSelection()
    {
        var ranking = new PlayersRanking([new("Q1", 0.9, 40), new("Q2", 0.8, 30), new("Q3", 0.7, 25), new("Q9", 0.99, 50)]);

        var ranks = ranking.RankAmong([CreateMovie(1), CreateMovie(2, isSelected: false), CreateMovie(3), CreateMovie(4)]);

        Assert.Equal(2, ranks.Count);
        Assert.Equal(new PlayerRank(1, 40), ranks[1]);
        Assert.Equal(new PlayerRank(2, 25), ranks[3]);
    }

    [Fact]
    public void RankAmong_GivesTheSameRankToEqualScores()
    {
        var ranking = new PlayersRanking([new("Q1", 0.8, 20), new("Q2", 0.8, 20), new("Q3", 0.7, 20)]);

        var ranks = ranking.RankAmong([CreateMovie(1), CreateMovie(2), CreateMovie(3)]);

        Assert.Equal([1, 1, 3], new long[] { 1, 2, 3 }.Select(id => ranks[id].Rank));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"movies":[null]}""")]
    [InlineData("""{"movies":[{"score":1}]}""")]
    [InlineData("<html>")]
    public void FromJson_RefusesWhatIsNotARanking(string json) =>
        Assert.Null(PlayersRanking.FromJson(Encoding.UTF8.GetBytes(json)));

    private static Movie CreateMovie(long id, bool isSelected = true) =>
        new() { Id = id, CatalogId = $"Q{id}", Title = $"Film {id}", IsSelected = isSelected };
}

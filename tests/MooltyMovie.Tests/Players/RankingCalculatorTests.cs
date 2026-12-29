using MooltyMovie.Server.Players;

namespace MooltyMovie.Tests.Players;

public sealed class RankingCalculatorTests
{
    [Fact]
    public void Build_ComparesPlacesAndNotElo()
    {
        var calculator = new RankingCalculator();
        calculator.Add([new("Q1", 2400, 50), new("Q2", 2300, 50), new("Q3", 1000, 50)]);
        calculator.Add([new("Q2", 1510, 50), new("Q1", 1500, 50), new("Q3", 1490, 50)]);
        calculator.Add([new("Q2", 1510, 50), new("Q1", 1500, 50), new("Q3", 1490, 50)]);

        Assert.Equal(["Q2", "Q1", "Q3"], calculator.Build(1, DateTimeOffset.UnixEpoch).Movies.Select(movie => movie.Id));
    }

    [Fact]
    public void Build_WeighsMoviesPlayedOftenMore()
    {
        var calculator = new RankingCalculator();
        calculator.Add([new("Q1", 1600, 60), new("Q2", 1500, 60)]);
        calculator.Add([new("Q1", 1400, 1), new("Q2", 1500, 60)]);

        var movies = calculator.Build(1, DateTimeOffset.UnixEpoch).Movies;

        Assert.Equal("Q1", movies[0].Id);
    }

    [Fact]
    public void Build_PrefersManyPlayersToOneFan()
    {
        var calculator = new RankingCalculator();
        calculator.Add([new("Q9", 1900, 60), new("Q1", 1500, 60), new("Q2", 1400, 60)]);
        for (var player = 0; player < 30; player++)
        {
            calculator.Add([new("Q1", 1700, 30), new("Q2", 1500, 30), new("Q3", 1300, 30)]);
        }

        Assert.Equal("Q1", calculator.Build(1, DateTimeOffset.UnixEpoch).Movies[0].Id);
    }

    [Fact]
    public void Build_SharesThePlaceOfEqualMovies()
    {
        var calculator = new RankingCalculator();
        calculator.Add([new("Q1", 1500, 30), new("Q2", 1500, 30)]);

        Assert.All(calculator.Build(1, DateTimeOffset.UnixEpoch).Movies, movie => Assert.Equal(0.5, movie.Score));
    }
}

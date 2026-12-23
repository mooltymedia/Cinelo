using Cinelo.Core.Movies;
using Cinelo.Core.Ranking;

namespace Cinelo.Tests.Ranking;

public sealed class RankingBuilderTests
{
    private static Movie CreateMovie(
        long id,
        string title,
        double eloRating = Movie.InitialEloRating,
        int duelCount = 0,
        int winCount = 0,
        bool isPresent = true) =>
        new()
        {
            Id = id,
            FileName = $"{id}.mkv",
            Title = title,
            EloRating = eloRating,
            DuelCount = duelCount,
            WinCount = winCount,
            IsPresent = isPresent,
        };

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(3, 5, true)]
    [InlineData(2, 0, false)]
    [InlineData(4, 5, false)]
    public void HasMedal_NeedsATopThreeRankAndAWin(int rank, int winCount, bool expected)
    {
        var entry = new RankingEntry(rank, CreateMovie(1, "Alien", duelCount: 6, winCount: winCount));

        Assert.Equal(expected, entry.HasMedal);
    }

    [Fact]
    public void Build_SortsRankedMoviesByEloThenListsUnrankedByTitle()
    {
        var movies = new[]
        {
            CreateMovie(1, "Zorro"),
            CreateMovie(2, "Alien", 1480, 1, 0),
            CreateMovie(3, "Brazil", 1560, 3, 3),
            CreateMovie(4, "Amélie"),
            CreateMovie(5, "Casino", 1520, 1, 1),
        };

        var ranking = RankingBuilder.Build(movies);

        Assert.Equal(["Brazil", "Casino", "Alien", "Amélie", "Zorro"], ranking.Select(entry => entry.Movie.Title));
        Assert.Equal([1, 2, 3, null, null], ranking.Select(entry => entry.Rank));
    }

    [Fact]
    public void Build_LeavesOutMissingMovies()
    {
        var ranking = RankingBuilder.Build([CreateMovie(1, "Présent", 1520, 1, 1), CreateMovie(2, "Absent", 1600, 5, 5, isPresent: false)]);

        Assert.Equal("Présent", Assert.Single(ranking).Movie.Title);
    }

    [Fact]
    public void Build_PutsExcludedMoviesLastWithoutRank()
    {
        var ranking = RankingBuilder.Build(
        [
            CreateMovie(1, "Premier", 1560, 3, 3),
            new Movie { Id = 2, FileName = "2.mkv", Title = "Écarté", EloRating = 1600, DuelCount = 5, WinCount = 5, Exclusion = MovieExclusion.NotSeen },
            CreateMovie(3, "Second", 1480, 1, 0),
            CreateMovie(4, "Jamais vu"),
        ]);

        Assert.Equal(["Premier", "Second", "Jamais vu", "Écarté"], ranking.Select(entry => entry.Movie.Title));
        Assert.Equal([1, 2, null, null], ranking.Select(entry => entry.Rank));
        Assert.True(ranking[^1].IsExcluded);
    }

    [Fact]
    public void Build_GivesTheSameRankToEqualRatings()
    {
        var ranking = RankingBuilder.Build(
        [
            CreateMovie(1, "A", 1520, 1, 1),
            CreateMovie(2, "B", 1520, 4, 2),
            CreateMovie(3, "C", 1480, 1, 0),
        ]);

        Assert.Equal(["B", "A", "C"], ranking.Select(entry => entry.Movie.Title));
        Assert.Equal([1, 1, 3], ranking.Select(entry => entry.Rank));
    }

    [Fact]
    public void RankingEntry_ComputesWinRateAndLosses()
    {
        var ranking = RankingBuilder.Build(
        [
            CreateMovie(1, "Nouveau", 1540, 4, 3),
            CreateMovie(2, "Établi", 1600, 12, 9),
            CreateMovie(3, "Jamais vu"),
        ]);

        var established = ranking.Single(entry => entry.Movie.Title == "Établi");
        Assert.Equal(0.75, established.WinRate);
        Assert.Equal(3, established.LossCount);


        var unseen = ranking.Single(entry => entry.Movie.Title == "Jamais vu");
        Assert.Null(unseen.WinRate);
        Assert.False(unseen.IsRanked);
    }
}

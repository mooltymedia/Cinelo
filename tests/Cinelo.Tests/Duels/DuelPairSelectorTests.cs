using Cinelo.Core.Duels;
using Cinelo.Core.Movies;

namespace Cinelo.Tests.Duels;

public sealed class DuelPairSelectorTests
{
    private static Movie CreateMovie(long id, double eloRating = Movie.InitialEloRating, int duelCount = 0, bool isPresent = true) =>
        new()
        {
            Id = id,
            FileName = $"{id}.mkv",
            Title = $"Film {id}",
            EloRating = eloRating,
            DuelCount = duelCount,
            IsPresent = isPresent,
        };

    private static List<Movie> CreateMovies(int count, int duelCount = 0) =>
        [.. Enumerable.Range(1, count).Select(id => CreateMovie(id, duelCount: duelCount))];

    [Fact]
    public void SelectPair_WithFewerThanTwoPresentMovies_ReturnsNull()
    {
        var selector = new DuelPairSelector(new Random(1));
        var movies = new List<Movie> { CreateMovie(1), CreateMovie(2, isPresent: false) };

        Assert.Null(selector.SelectPair(movies, []));
    }

    [Fact]
    public void SelectPair_NeverPairsAMovieWithItselfOrAMissingMovie()
    {
        var selector = new DuelPairSelector(new Random(2));
        var movies = CreateMovies(5);
        movies.Add(CreateMovie(99, isPresent: false));

        for (var attempt = 0; attempt < 500; attempt++)
        {
            var (left, right) = selector.SelectPair(movies, [])!.Value;

            Assert.NotEqual(left, right);
            Assert.NotEqual(99, left);
            Assert.NotEqual(99, right);
        }
    }

    [Fact]
    public void SelectPair_NeverProposesExcludedMovies()
    {
        var selector = new DuelPairSelector(new Random(9));
        var movies = CreateMovies(4);
        movies.Add(new Movie { Id = 10, FileName = "10.mkv", Title = "Pas vu", Exclusion = MovieExclusion.NotSeen });
        movies.Add(new Movie { Id = 11, FileName = "11.mkv", Title = "Sans intérêt", Exclusion = MovieExclusion.NotInterested });

        for (var attempt = 0; attempt < 300; attempt++)
        {
            var (left, right) = selector.SelectPair(movies, [])!.Value;

            Assert.True(left < 10 && right < 10);
        }
    }

    [Fact]
    public void SelectOpponent_PrefersAnUnplayedOpponentAndSkipsExcludedMovies()
    {
        var selector = new DuelPairSelector(new Random(11));
        var movies = CreateMovies(4);
        movies.Add(new Movie { Id = 10, FileName = "10.mkv", Title = "Écarté", Exclusion = MovieExclusion.NotSeen });
        IReadOnlyList<DuelSummary> history =
        [
            new DuelSummary(1, 2, 1),
            new DuelSummary(1, 3, 3),
        ];

        for (var attempt = 0; attempt < 100; attempt++)
        {
            Assert.Equal(4, selector.SelectOpponent(movies, history, 1));
        }
    }

    [Fact]
    public void SelectOpponent_ForAnUnknownOrExcludedMovie_ReturnsNull()
    {
        var selector = new DuelPairSelector(new Random(12));
        var movies = CreateMovies(3);
        movies.Add(new Movie { Id = 10, FileName = "10.mkv", Title = "Écarté", Exclusion = MovieExclusion.NotSeen });

        Assert.Null(selector.SelectOpponent(movies, [], 10));
        Assert.Null(selector.SelectOpponent(movies, [], 99));
    }

    [Fact]
    public void SelectPair_WhenOnlyOneMovieIsNotExcluded_ReturnsNull()
    {
        var selector = new DuelPairSelector(new Random(10));
        var movies = new List<Movie>
        {
            CreateMovie(1),
            new() { Id = 2, FileName = "2.mkv", Title = "Écarté", Exclusion = MovieExclusion.NotSeen },
        };

        Assert.Null(selector.SelectPair(movies, []));
    }

    [Fact]
    public void SelectPair_WithTwoMovies_AlwaysPairsThemEvenRightAfterTheirDuel()
    {
        var selector = new DuelPairSelector(new Random(3));
        var history = new List<DuelSummary> { new(1, 2, 1) };

        var (left, right) = selector.SelectPair(CreateMovies(2), history)!.Value;

        Assert.Equal([1L, 2L], new[] { left, right }.Order());
    }

    [Fact]
    public void SelectPair_SkipsMoviesSeenInTheLastDuels()
    {
        var selector = new DuelPairSelector(new Random(4));
        var movies = CreateMovies(100);
        var history = Enumerable.Range(0, DuelPairSelector.MaxCooldownDuels)
            .Select(index => new DuelSummary(1 + index * 2, 2 + index * 2, 1 + index * 2))
            .ToList();
        var recentMovieIds = history.SelectMany(duel => new[] { duel.LeftMovieId, duel.RightMovieId }).ToHashSet();

        for (var attempt = 0; attempt < 300; attempt++)
        {
            var (left, right) = selector.SelectPair(movies, history)!.Value;

            Assert.DoesNotContain(left, recentMovieIds);
            Assert.DoesNotContain(right, recentMovieIds);
        }
    }

    [Fact]
    public void SelectPair_AvoidsRepeatingAPairAlreadyPlayed()
    {
        var selector = new DuelPairSelector(new Random(5));
        var movies = CreateMovies(3);
        var history = new List<DuelSummary> { new(1, 2, 1), new(1, 3, 3) };

        for (var attempt = 0; attempt < 200; attempt++)
        {
            var (left, right) = selector.SelectPair(movies, history)!.Value;
            var ids = new[] { left, right }.Order().ToArray();

            Assert.Equal([2L, 3L], ids);
        }
    }

    [Fact]
    public void SelectPair_FavorsMoviesWithFewerDuels()
    {
        var selector = new DuelPairSelector(new Random(6));
        var movies = new List<Movie>();
        movies.AddRange(Enumerable.Range(1, 50).Select(id => CreateMovie(id, duelCount: 40)));
        movies.AddRange(Enumerable.Range(51, 50).Select(id => CreateMovie(id)));

        var history = Enumerable.Range(1, 50)
            .SelectMany(id => Enumerable.Range(0, 40).Select(_ => new DuelSummary(id, id == 50 ? 1 : id + 1, id)))
            .Reverse()
            .ToList();

        var newcomerAppearances = 0;
        for (var attempt = 0; attempt < 1000; attempt++)
        {
            var (left, right) = selector.SelectPair(movies, history)!.Value;
            newcomerAppearances += (left > 50 ? 1 : 0) + (right > 50 ? 1 : 0);
        }

        Assert.True(newcomerAppearances > 1500, $"Nouveaux films vus {newcomerAppearances} fois sur 2000.");
    }

    [Fact]
    public void SelectPair_AlwaysIncludesAMovieWithoutDuelWhileThereIsOne()
    {
        var selector = new DuelPairSelector(new Random(12));
        var movies = new List<Movie>();
        movies.AddRange(Enumerable.Range(1, 60).Select(id => CreateMovie(id, duelCount: 3)));
        movies.AddRange(Enumerable.Range(61, 3).Select(id => CreateMovie(id)));

        for (var attempt = 0; attempt < 500; attempt++)
        {
            var (left, right) = selector.SelectPair(movies, [])!.Value;

            Assert.True(left > 60 || right > 60, $"Duel {left} contre {right} sans film neuf.");
        }
    }

    [Fact]
    public void SelectPair_OnceEveryMovieHasPlayed_PicksAmongAllMovies()
    {
        var selector = new DuelPairSelector(new Random(13));
        var movies = CreateMovies(20, duelCount: 2);
        var seen = new HashSet<long>();

        for (var attempt = 0; attempt < 500; attempt++)
        {
            var (left, right) = selector.SelectPair(movies, [])!.Value;
            seen.Add(left);
            seen.Add(right);
        }

        Assert.Equal(20, seen.Count);
    }

    [Fact]
    public void SelectPair_PrefersOpponentsWithCloseRatings()
    {
        var movies = new List<Movie>();
        movies.AddRange(Enumerable.Range(1, 40).Select(id => CreateMovie(id, eloRating: 1500 + id * 10, duelCount: 40)));
        movies.AddRange(Enumerable.Range(41, 40).Select(id => CreateMovie(id, eloRating: 1000 + id, duelCount: 40)));
        var selector = new DuelPairSelector(new Random(7));

        var gaps = Enumerable.Range(0, 1000)
            .Select(_ => selector.SelectPair(movies, [])!.Value)
            .Select(pair => Math.Abs(movies.Single(m => m.Id == pair.LeftMovieId).EloRating - movies.Single(m => m.Id == pair.RightMovieId).EloRating))
            .ToList();

        Assert.True(gaps.Average() < 200, $"Écart moyen {gaps.Average():0}.");
    }

    [Fact]
    public void SelectPair_PutsEachMovieOnBothSides()
    {
        var selector = new DuelPairSelector(new Random(8));
        var movies = CreateMovies(2);

        var leftIds = Enumerable.Range(0, 200).Select(_ => selector.SelectPair(movies, [])!.Value.LeftMovieId).ToList();

        Assert.Contains(1L, leftIds);
        Assert.Contains(2L, leftIds);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(5, 0)]
    [InlineData(6, 1)]
    [InlineData(20, 4)]
    [InlineData(536, 10)]
    public void CooldownDuelCount_LeavesEnoughMoviesAvailable(int candidateCount, int expected) =>
        Assert.Equal(expected, DuelPairSelector.CooldownDuelCount(candidateCount));
}

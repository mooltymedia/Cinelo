using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Duels;
using Cinelo.Core.Library;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Tests.Data;

namespace Cinelo.Tests.Duels;

public sealed class DuelServiceTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();
    private readonly MutableTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 20, 21, 0, 0, TimeSpan.Zero));
    private readonly MovieRepository _movieRepository;
    private readonly DuelRepository _duelRepository;
    private readonly ProfileContext _profileContext = new();
    private readonly DuelService _service;

    public DuelServiceTests()
    {
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, TimeProvider.System)
            .MigrateAsync()
            .GetAwaiter()
            .GetResult();

        _movieRepository = new MovieRepository(_database.ConnectionFactory);
        _duelRepository = new DuelRepository(_database.ConnectionFactory);
        _service = new DuelService(_movieRepository, _duelRepository, new DuelPairSelector(new Random(1)), _profileContext, _timeProvider);
    }

    public void Dispose() => _database.Dispose();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private async Task<DuelPair> AddMoviesAndGetPairAsync(int count = 2)
    {
        var moviesDirectory = Path.Combine(_database.Directory, "Films");
        Directory.CreateDirectory(moviesDirectory);
        for (var index = 1; index <= count; index++)
        {
            await File.WriteAllTextAsync(Path.Combine(moviesDirectory, $"Film {index} (2000) [tmdbid={index}].mkv"), string.Empty, CancellationToken);
        }

        await new LibrarySynchronizer(_movieRepository, _timeProvider).SynchronizeAsync(moviesDirectory, CancellationToken);

        return (await _service.GetNextPairAsync(CancellationToken))!;
    }

    private async Task<Dictionary<long, Movie>> GetMoviesAsync() =>
        (await _movieRepository.GetForProfileAsync(_profileContext.Current, CancellationToken)).ToDictionary(movie => movie.Id);

    [Fact]
    public async Task GetNextPairAsync_WithoutMovies_ReturnsNull() =>
        Assert.Null(await _service.GetNextPairAsync(CancellationToken));

    [Fact]
    public async Task RecordAsync_WhenLeftWins_UpdatesRatingsAndCounters()
    {
        var pair = await AddMoviesAndGetPairAsync();

        var result = await _service.RecordAsync(pair, DuelOutcome.LeftWins, CancellationToken);

        Assert.Equal(1520, result.LeftEloAfter, 10);
        Assert.Equal(20, result.LeftEloChange, 10);

        var movies = await GetMoviesAsync();
        var winner = movies[pair.Left.Id];
        var loser = movies[pair.Right.Id];
        Assert.Equal(1520, winner.EloRating, 10);
        Assert.Equal(1480, loser.EloRating, 10);
        Assert.Equal((1, 1), (winner.DuelCount, winner.WinCount));
        Assert.Equal((1, 0), (loser.DuelCount, loser.WinCount));
        Assert.Equal(_timeProvider.GetUtcNow(), winner.LastDuelAt);
        Assert.Equal(1, await _service.CountDecidedAsync(CancellationToken));
    }

    [Fact]
    public async Task RecordAsync_WhenSkipped_KeepsRatingsButRemembersTheDuel()
    {
        var pair = await AddMoviesAndGetPairAsync();

        await _service.RecordAsync(pair, DuelOutcome.Skipped, CancellationToken);

        var movies = await GetMoviesAsync();
        Assert.All(movies.Values, movie =>
        {
            Assert.Equal(Movie.InitialEloRating, movie.EloRating);
            Assert.Equal(0, movie.DuelCount);
            Assert.Null(movie.LastDuelAt);
        });

        var history = await _duelRepository.GetHistoryNewestFirstAsync(_profileContext.Current.Id, CancellationToken);
        Assert.True(Assert.Single(history).IsSkipped);
        Assert.Equal(0, await _service.CountDecidedAsync(CancellationToken));
    }

    [Fact]
    public async Task UndoLastAsync_RestoresRatingsAndReturnsTheSamePair()
    {
        var pair = await AddMoviesAndGetPairAsync();
        await _service.RecordAsync(pair, DuelOutcome.RightWins, CancellationToken);

        var undone = await _service.UndoLastAsync(CancellationToken);

        Assert.NotNull(undone);
        Assert.Equal((pair.Left.Id, pair.Right.Id), (undone.Left.Id, undone.Right.Id));
        Assert.All((await GetMoviesAsync()).Values, movie =>
        {
            Assert.Equal(Movie.InitialEloRating, movie.EloRating);
            Assert.Equal((0, 0), (movie.DuelCount, movie.WinCount));
            Assert.Null(movie.LastDuelAt);
        });
        Assert.Empty(await _duelRepository.GetHistoryNewestFirstAsync(_profileContext.Current.Id, CancellationToken));
    }

    [Fact]
    public async Task UndoLastAsync_AfterTwoDuels_KeepsTheFirstDuelDate()
    {
        var first = await AddMoviesAndGetPairAsync();
        var firstDate = _timeProvider.GetUtcNow();
        await _service.RecordAsync(first, DuelOutcome.LeftWins, CancellationToken);

        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        var movies = await GetMoviesAsync();
        var second = new DuelPair(movies[first.Left.Id], movies[first.Right.Id]);
        await _service.RecordAsync(second, DuelOutcome.LeftWins, CancellationToken);

        await _service.UndoLastAsync(CancellationToken);

        movies = await GetMoviesAsync();
        Assert.Equal(1520, movies[first.Left.Id].EloRating, 10);
        Assert.Equal(1, movies[first.Left.Id].DuelCount);
        Assert.Equal(firstDate, movies[first.Left.Id].LastDuelAt);
    }

    [Fact]
    public async Task SetExclusionAsync_StoresTheReasonAndKeepsTheMovieOutOfDuels()
    {
        var pair = await AddMoviesAndGetPairAsync(3);

        await _service.SetExclusionAsync(pair.Left.Id, MovieExclusion.NotSeen, CancellationToken);
        await _service.SetExclusionAsync(pair.Right.Id, MovieExclusion.NotInterested, CancellationToken);

        var movies = await GetMoviesAsync();
        Assert.Equal(MovieExclusion.NotSeen, movies[pair.Left.Id].Exclusion);
        Assert.Equal(MovieExclusion.NotInterested, movies[pair.Right.Id].Exclusion);
        Assert.Equal(
            ["not_interested", "not_seen"],
            (await _database.QueryStringsAsync("SELECT exclusion_reason FROM profile_movies WHERE exclusion_reason IS NOT NULL ORDER BY 1;")));

        Assert.Null(await _service.GetNextPairAsync(CancellationToken));
    }

    [Fact]
    public async Task SetExclusionAsync_WithNull_RestoresTheMovie()
    {
        var pair = await AddMoviesAndGetPairAsync();
        await _service.SetExclusionAsync(pair.Left.Id, MovieExclusion.NotSeen, CancellationToken);
        Assert.Null(await _service.GetNextPairAsync(CancellationToken));

        await _service.SetExclusionAsync(pair.Left.Id, null, CancellationToken);

        Assert.Null((await GetMoviesAsync())[pair.Left.Id].Exclusion);
        Assert.NotNull(await _service.GetNextPairAsync(CancellationToken));
    }

    [Fact]
    public async Task RefreshPairAsync_ReturnsCurrentMovieData()
    {
        var pair = await AddMoviesAndGetPairAsync();
        await _service.RecordAsync(pair, DuelOutcome.LeftWins, CancellationToken);

        var refreshed = await _service.RefreshPairAsync(pair, CancellationToken);

        Assert.NotNull(refreshed);
        Assert.Equal(1520, refreshed.Left.EloRating, 10);
        Assert.Equal(1, refreshed.Right.DuelCount);
    }

    [Fact]
    public async Task ReplaceMovieAsync_KeepsTheOtherMovieOnItsSide()
    {
        var pair = await AddMoviesAndGetPairAsync(6);
        await _service.SetExclusionAsync(pair.Left.Id, MovieExclusion.NotSeen, CancellationToken);

        var replaced = await _service.ReplaceMovieAsync(pair, pair.Left.Id, CancellationToken);

        Assert.NotNull(replaced);
        Assert.Equal(pair.Right.Id, replaced.Right.Id);
        Assert.NotEqual(pair.Left.Id, replaced.Left.Id);
        Assert.NotEqual(pair.Right.Id, replaced.Left.Id);
    }

    [Fact]
    public async Task ReplaceMovieAsync_WhenNoOpponentRemains_FallsBackToANewPair()
    {
        var pair = await AddMoviesAndGetPairAsync(2);
        await _service.SetExclusionAsync(pair.Right.Id, MovieExclusion.NotSeen, CancellationToken);

        Assert.Null(await _service.ReplaceMovieAsync(pair, pair.Right.Id, CancellationToken));
    }

    [Fact]
    public async Task GetRankingAsync_RanksTheWinnerFirstAndLeavesOthersUnranked()
    {
        var pair = await AddMoviesAndGetPairAsync(3);
        await _service.RecordAsync(pair, DuelOutcome.RightWins, CancellationToken);

        var ranking = await _service.GetRankingAsync(CancellationToken);

        Assert.Equal(3, ranking.Count);
        Assert.Equal(1, ranking[pair.Right.Id].Rank);
        Assert.Equal(2, ranking[pair.Left.Id].Rank);
        Assert.Single(ranking.Values, entry => entry.Rank is null);
    }

    [Fact]
    public async Task Profiles_KeepTheirOwnDuelsRatingsAndExclusions()
    {
        var pair = await AddMoviesAndGetPairAsync(3);
        await _service.RecordAsync(pair, DuelOutcome.LeftWins, CancellationToken);
        await _service.SetExclusionAsync(pair.Right.Id, MovieExclusion.NotSeen, CancellationToken);

        var profiles = new ProfileRepository(_database.ConnectionFactory);
        _profileContext.Set(await profiles.AddAsync("Léa", ProfileKind.General, ProfileSource.Library, _timeProvider.GetUtcNow(), CancellationToken));

        var movies = await GetMoviesAsync();
        Assert.All(movies.Values, movie =>
        {
            Assert.Equal(Movie.InitialEloRating, movie.EloRating);
            Assert.Equal(0, movie.DuelCount);
            Assert.Null(movie.Exclusion);
        });
        Assert.Equal(0, await _service.CountDecidedAsync(CancellationToken));
        Assert.Null(await _service.UndoLastAsync(CancellationToken));

        _profileContext.Set(Profile.Default);
        movies = await GetMoviesAsync();
        Assert.Equal(1520, movies[pair.Left.Id].EloRating, 10);
        Assert.Equal(MovieExclusion.NotSeen, movies[pair.Right.Id].Exclusion);
        Assert.Equal(1, await _service.CountDecidedAsync(CancellationToken));

        Assert.Equal([1, 0], (await profiles.GetAllAsync(CancellationToken)).Select(profile => profile.DuelCount));
    }

    [Fact]
    public async Task ChildProfile_OnlyGetsChildrenMoviesAndHonoursTheOverride()
    {
        await AddMoviesAndGetPairAsync(4);
        await _database.ExecuteAsync("UPDATE movies SET genres = 'Animation, Familial' WHERE id = 1;");
        await _database.ExecuteAsync("UPDATE movies SET genres = 'Familial' WHERE id = 2;");
        await _database.ExecuteAsync("UPDATE movies SET genres = 'Horreur' WHERE id = 3;");
        await _database.ExecuteAsync("UPDATE movies SET genres = 'Comédie' WHERE id = 4;");

        var profiles = new ProfileRepository(_database.ConnectionFactory);
        var child = await profiles.AddAsync("Tom", ProfileKind.Child, ProfileSource.Library, _timeProvider.GetUtcNow(), CancellationToken);

        Assert.Equal([1L, 2L], (await _movieRepository.GetForProfileAsync(child, CancellationToken)).Select(movie => movie.Id));

        await _movieRepository.SetForChildrenAsync(2, false, _timeProvider.GetUtcNow(), CancellationToken);
        await _movieRepository.SetForChildrenAsync(4, true, _timeProvider.GetUtcNow(), CancellationToken);

        Assert.Equal([1L, 4L], (await _movieRepository.GetForProfileAsync(child, CancellationToken)).Select(movie => movie.Id));
        Assert.Equal(4, (await _movieRepository.GetForProfileAsync(Profile.Default, CancellationToken)).Count);

        _profileContext.Set(child);
        var pair = await _service.GetNextPairAsync(CancellationToken);
        Assert.NotNull(pair);
        Assert.Equal([1L, 4L], new[] { pair.Left.Id, pair.Right.Id }.Order());
    }

    [Fact]
    public async Task ArthouseProfile_OnlyGetsArthouseMoviesAndHonoursTheOverride()
    {
        await AddMoviesAndGetPairAsync(4);
        await _database.ExecuteAsync("UPDATE movies SET genres = 'Drame, Romance', release_year = 2016 WHERE id = 1;");
        await _database.ExecuteAsync("UPDATE movies SET genres = 'Documentaire', release_year = 2016 WHERE id = 2;");
        await _database.ExecuteAsync("UPDATE movies SET genres = 'Action', release_year = 2016 WHERE id = 3;");
        await _database.ExecuteAsync("UPDATE movies SET genres = 'Comédie', release_year = 2016 WHERE id = 4;");

        var profiles = new ProfileRepository(_database.ConnectionFactory);
        await profiles.AddAsync("Emma", ProfileKind.Arthouse, ProfileSource.Library, _timeProvider.GetUtcNow(), CancellationToken);
        var arthouse = (await profiles.GetAllAsync(CancellationToken)).Single(profile => profile.Name == "Emma");

        Assert.Equal(ProfileKind.Arthouse, arthouse.Kind);
        Assert.Equal([1L, 2L], (await _movieRepository.GetForProfileAsync(arthouse, CancellationToken)).Select(movie => movie.Id));

        await _movieRepository.SetForArthouseAsync(2, false, _timeProvider.GetUtcNow(), CancellationToken);
        await _movieRepository.SetForArthouseAsync(4, true, _timeProvider.GetUtcNow(), CancellationToken);

        Assert.Equal([1L, 4L], (await _movieRepository.GetForProfileAsync(arthouse, CancellationToken)).Select(movie => movie.Id));
    }

    [Fact]
    public async Task UndoLastAsync_WithoutDuels_ReturnsNull() =>
        Assert.Null(await _service.UndoLastAsync(CancellationToken));
}

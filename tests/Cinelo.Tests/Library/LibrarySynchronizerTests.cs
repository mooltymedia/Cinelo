using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Library;
using Cinelo.Core.Movies;
using Cinelo.Tests.Data;

namespace Cinelo.Tests.Library;

public sealed class LibrarySynchronizerTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();
    private readonly string _moviesDirectory;
    private readonly MovieRepository _repository;
    private readonly MutableTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly LibrarySynchronizer _synchronizer;

    public LibrarySynchronizerTests()
    {
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, TimeProvider.System)
            .MigrateAsync()
            .GetAwaiter()
            .GetResult();

        _moviesDirectory = Path.Combine(_database.Directory, "Films");
        Directory.CreateDirectory(_moviesDirectory);

        _repository = new MovieRepository(_database.ConnectionFactory);
        _synchronizer = new LibrarySynchronizer(_repository, _timeProvider);
    }

    public void Dispose() => _database.Dispose();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SynchronizeAsync_OnFirstRun_AddsMoviesAndIgnoresTrailers()
    {
        CreateFiles(
            "Jurassic Park (1993) [BDRip][tmdbid=329].mkv",
            "Jurassic Park (1993) [BDRip][tmdbid=329]-trailer.mp4",
            "L'avare (1999) [DVDRip].mkv",
            "L'avare (1999) [DVDRip]-poster.jpg",
            "Thumbs.db");

        var result = await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.True(result.IsDirectoryAvailable);
        Assert.Equal(2, result.PresentCount);
        Assert.Equal(2, result.AddedCount);

        var movies = await _repository.GetAllAsync(CancellationToken);
        Assert.Collection(
            movies.OrderBy(movie => movie.Title),
            movie =>
            {
                Assert.Equal("Jurassic Park", movie.Title);
                Assert.Equal(1993, movie.ReleaseYear);
                Assert.Equal(329, movie.TmdbId);
                Assert.Equal(Movie.InitialEloRating, movie.EloRating);
                Assert.True(movie.IsPresent);
                Assert.Equal(_timeProvider.GetUtcNow(), movie.CreatedAt);
            },
            movie =>
            {
                Assert.Equal("L'avare", movie.Title);
                Assert.Null(movie.TmdbId);
            });
    }

    [Fact]
    public async Task SynchronizeAsync_WhenNothingChanged_SavesNothing()
    {
        CreateFiles("Jurassic Park (1993) [tmdbid=329].mkv");
        await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);
        _timeProvider.Advance(TimeSpan.FromDays(1));

        var result = await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.Equal((1, 0, 0, 0, 0), (result.PresentCount, result.AddedCount, result.UpdatedCount, result.ReturnedCount, result.MissingCount));
        var movie = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal(movie.CreatedAt, movie.UpdatedAt);
    }

    [Fact]
    public async Task SynchronizeAsync_WhenFileIsRenamed_KeepsTheSameMovie()
    {
        CreateFiles("Jurassic Park (1993) [DVDRip][tmdbid=329].avi");
        await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);
        var original = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        await _database.ExecuteAsync($"UPDATE movies SET elo_rating = 1612, duel_count = 9 WHERE id = {original.Id};");

        File.Move(
            Path.Combine(_moviesDirectory, "Jurassic Park (1993) [DVDRip][tmdbid=329].avi"),
            Path.Combine(_moviesDirectory, "Jurassic Park (1993) [BDRip][tmdbid=329].mkv"));

        var result = await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.Equal((0, 1, 0), (result.AddedCount, result.UpdatedCount, result.MissingCount));
        var renamed = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal(original.Id, renamed.Id);
        Assert.Equal("Jurassic Park (1993) [BDRip][tmdbid=329].mkv", renamed.FileName);
        Assert.Equal(1612, renamed.EloRating);
        Assert.Equal(9, renamed.DuelCount);
    }

    [Fact]
    public async Task SynchronizeAsync_WhenFileDisappearsThenReturns_KeepsItsHistory()
    {
        CreateFiles("Jurassic Park (1993) [tmdbid=329].mkv", "Homefront (2013) [tmdbid=204082].mkv");
        await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);
        await _database.ExecuteAsync("UPDATE movies SET elo_rating = 1450 WHERE tmdb_id = 204082;");

        File.Delete(Path.Combine(_moviesDirectory, "Homefront (2013) [tmdbid=204082].mkv"));
        var missingResult = await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.Equal((1, 1), (missingResult.PresentCount, missingResult.MissingCount));
        Assert.Equal(1, await _repository.CountPresentAsync(CancellationToken));

        CreateFiles("Homefront (2013) [tmdbid=204082].mkv");
        var returnedResult = await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.Equal((2, 0, 1), (returnedResult.PresentCount, returnedResult.AddedCount, returnedResult.ReturnedCount));
        var homefront = Assert.Single(await _repository.GetAllAsync(CancellationToken), movie => movie.TmdbId == 204082);
        Assert.True(homefront.IsPresent);
        Assert.Equal(1450, homefront.EloRating);
    }

    [Fact]
    public async Task SynchronizeAsync_WhenTitleCameFromTmdb_KeepsIt()
    {
        CreateFiles("Jurassic World - Le Monde d’après (2022) [tmdbid=507086].mkv");
        await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);
        await _database.ExecuteAsync(
            "UPDATE movies SET title = 'Jurassic World : Le Monde d''après', metadata_updated_at = '2026-12-20T11:00:00Z';");

        File.Move(
            Path.Combine(_moviesDirectory, "Jurassic World - Le Monde d’après (2022) [tmdbid=507086].mkv"),
            Path.Combine(_moviesDirectory, "Jurassic World - Le Monde d’après (2022) [BDRip][tmdbid=507086].mkv"));
        await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        var movie = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal("Jurassic World : Le Monde d'après", movie.Title);
        Assert.Equal("Jurassic World - Le Monde d’après (2022) [BDRip][tmdbid=507086].mkv", movie.FileName);
    }

    [Fact]
    public async Task SynchronizeAsync_WithTwoFilesForTheSameTmdbId_KeepsOneAndReportsTheOther()
    {
        CreateFiles("Jurassic Park (1993) [BDRip][tmdbid=329].mkv", "Jurassic Park (1993) [DVDRip][tmdbid=329].avi");

        var result = await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.Equal(1, result.AddedCount);
        Assert.Equal(["Jurassic Park (1993) [DVDRip][tmdbid=329].avi"], result.IgnoredDuplicateFiles);
    }

    [Fact]
    public async Task SynchronizeAsync_WhenDirectoryIsMissing_ChangesNothing()
    {
        CreateFiles("Jurassic Park (1993) [tmdbid=329].mkv");
        await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        var result = await _synchronizer.SynchronizeAsync(Path.Combine(_database.Directory, "NAS absent"), CancellationToken);

        Assert.False(result.IsDirectoryAvailable);
        Assert.Equal(1, result.PresentCount);
        Assert.Equal(1, await _repository.CountPresentAsync(CancellationToken));
    }

    [Fact]
    public async Task SynchronizeAsync_WhenDirectoryIsSuddenlyEmpty_ChangesNothing()
    {
        CreateFiles("Jurassic Park (1993) [tmdbid=329].mkv");
        await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);
        File.Delete(Path.Combine(_moviesDirectory, "Jurassic Park (1993) [tmdbid=329].mkv"));

        var result = await _synchronizer.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.False(result.IsDirectoryAvailable);
        Assert.Equal(1, await _repository.CountPresentAsync(CancellationToken));
    }

    private void CreateFiles(params string[] fileNames)
    {
        foreach (var fileName in fileNames)
        {
            File.WriteAllBytes(Path.Combine(_moviesDirectory, fileName), []);
        }
    }

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now += duration;
    }
}

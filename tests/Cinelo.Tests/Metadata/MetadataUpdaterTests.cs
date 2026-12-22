using System.Net;
using Cinelo.Core.Catalog;
using Cinelo.Core.Configuration;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Library;
using Cinelo.Core.Metadata;
using Cinelo.Core.Movies;
using Cinelo.Core.Tmdb;
using Cinelo.Tests.Data;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cinelo.Tests.Metadata;

public sealed class MetadataUpdaterTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();
    private readonly string _moviesDirectory;
    private readonly CineloPaths _paths;
    private readonly MovieRepository _repository;
    private readonly FakeTmdbClient _tmdbClient = new();

    public MetadataUpdaterTests()
    {
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, TimeProvider.System)
            .MigrateAsync()
            .GetAwaiter()
            .GetResult();

        _moviesDirectory = Path.Combine(_database.Directory, "Films");
        Directory.CreateDirectory(_moviesDirectory);
        _paths = new CineloPaths(_database.Directory);
        _repository = new MovieRepository(_database.ConnectionFactory);

        _tmdbClient.Movies[329] = new TmdbMovieDetails(
            329, "Jurassic Park", "Jurassic Park", 1993, 127, "Aventure, Science-Fiction", "Steven Spielberg", "Résumé", "/jurassic.jpg");
    }

    public void Dispose() => _database.Dispose();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task UpdateAsync_SavesMetadataAndDownloadsPoster()
    {
        await AddMoviesAsync("Jurassic Park (1993) [BDRip][tmdbid=329].mkv");
        var reports = new List<MetadataProgress>();

        var result = await CreateUpdater().UpdateAsync(new SynchronousProgress(reports.Add), CancellationToken);

        Assert.Equal((1, 1, 0, 0, 0), (result.MetadataUpdatedCount, result.PostersSavedCount, result.NotFoundCount, result.FailedCount, result.WithoutPosterCount));
        var movie = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal("Steven Spielberg", movie.Director);
        Assert.Equal(127, movie.RuntimeMinutes);
        Assert.Equal("Aventure, Science-Fiction", movie.Genres);
        Assert.Equal("/jurassic.jpg", movie.TmdbPosterPath);
        Assert.NotNull(movie.MetadataUpdatedAt);
        Assert.Equal("329.jpg", movie.PosterFileName);
        Assert.Equal(FakeTmdbClient.PosterBytes, await File.ReadAllBytesAsync(Path.Combine(_paths.PostersDirectory, "329.jpg"), CancellationToken));
        Assert.Equal(new MetadataProgress(1, 1), reports[^1]);
    }

    [Fact]
    public async Task UpdateAsync_SecondRun_DoesNotCallTmdbAgain()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        _tmdbClient.Calls.Clear();

        var result = await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        Assert.Empty(_tmdbClient.Calls);
        Assert.Equal(0, result.PostersSavedCount);
    }

    [Fact]
    public async Task UpdateAsync_WhenPosterFileWasDeleted_DownloadsItWithoutRefreshingMetadata()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        File.Delete(Path.Combine(_paths.PostersDirectory, "329.jpg"));
        _tmdbClient.Calls.Clear();

        var result = await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        Assert.Equal((0, 1), (result.MetadataUpdatedCount, result.PostersSavedCount));
        Assert.Equal(["poster:/jurassic.jpg"], _tmdbClient.Calls);
        Assert.True(File.Exists(Path.Combine(_paths.PostersDirectory, "329.jpg")));
    }

    [Fact]
    public async Task UpdateAsync_ForMovieWithoutTmdbId_CopiesTheLocalPoster()
    {
        await AddMoviesAsync("L'avare (1999) [DVDRip].mkv");
        await File.WriteAllBytesAsync(Path.Combine(_moviesDirectory, "L'avare (1999) [DVDRip]-poster.jpg"), [9, 8, 7], CancellationToken);

        var result = await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        Assert.Equal(1, result.PostersSavedCount);
        Assert.Empty(_tmdbClient.Calls);
        var movie = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal($"local-{movie.Id}.jpg", movie.PosterFileName);
        Assert.Equal([9, 8, 7], await File.ReadAllBytesAsync(Path.Combine(_paths.PostersDirectory, movie.PosterFileName!), CancellationToken));
    }

    [Fact]
    public async Task UpdateAsync_CountsMoviesNotFoundOrFailedOrWithoutPoster()
    {
        await AddMoviesAsync(
            "Inconnu (2000) [tmdbid=1].mkv",
            "En panne (2001) [tmdbid=2].mkv",
            "Sans affiche.mkv");
        _tmdbClient.FailingIds.Add(2);

        var result = await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        Assert.Equal((0, 0, 1, 1, 2), (result.MetadataUpdatedCount, result.PostersSavedCount, result.NotFoundCount, result.FailedCount, result.WithoutPosterCount));
    }

    [Fact]
    public async Task UpdateAsync_WithoutApiKey_OnlyCopiesLocalPosters()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv", "Les 3 Petits Cochons.mp4");
        await File.WriteAllBytesAsync(Path.Combine(_moviesDirectory, "Les 3 Petits Cochons-poster.jpg"), [1], CancellationToken);
        _tmdbClient.IsConfigured = false;

        var result = await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        Assert.False(result.IsTmdbConfigured);
        Assert.Empty(_tmdbClient.Calls);
        Assert.Equal((1, 1), (result.PostersSavedCount, result.WithoutPosterCount));
    }

    [Fact]
    public async Task UpdateAsync_IgnoresMissingMovies()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await _database.ExecuteAsync("UPDATE movies SET is_present = 0;");

        var result = await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        Assert.Empty(_tmdbClient.Calls);
        Assert.Equal(0, result.MetadataUpdatedCount);
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public async Task UpdateAsync_ForCatalogMovies_DownloadsOnlyWantedOfficialPosters(bool isConfigured, bool officialPosters, int expectedPosters)
    {
        var entry = new CatalogMovie("Q167726", 329, "Mon titre", null, 1993, 127, "Steven Spielberg", ["US"], "WORLD", ["action"]);
        await _repository.SaveCatalogChangesAsync(new CatalogChanges([entry], [], [], DateTimeOffset.UnixEpoch), CancellationToken);
        _tmdbClient.IsConfigured = isConfigured;

        var result = await CreateUpdater(officialPosters).UpdateAsync(cancellationToken: CancellationToken);

        Assert.Equal((expectedPosters, 0), (result.PostersSavedCount, result.WithoutPosterCount));
        var movie = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal("Mon titre", movie.Title);
        Assert.Null(movie.MetadataUpdatedAt);
        Assert.Equal(expectedPosters == 1 ? "329.jpg" : null, movie.PosterFileName);
    }

    private async Task AddMoviesAsync(params string[] fileNames)
    {
        foreach (var fileName in fileNames)
        {
            await File.WriteAllBytesAsync(Path.Combine(_moviesDirectory, fileName), [], CancellationToken);
        }

        await new LibrarySynchronizer(_repository, TimeProvider.System).SynchronizeAsync(_moviesDirectory, CancellationToken);
    }

    private MetadataUpdater CreateUpdater(bool officialPosters = true) => new(
        _repository,
        _tmdbClient,
        new CineloSettings { MoviesDirectory = _moviesDirectory, OfficialPosters = officialPosters },
        _paths,
        TimeProvider.System,
        NullLogger<MetadataUpdater>.Instance);

    private sealed class SynchronousProgress(Action<MetadataProgress> report) : IProgress<MetadataProgress>
    {
        private readonly Lock _lock = new();

        public void Report(MetadataProgress value)
        {
            lock (_lock)
            {
                report(value);
            }
        }
    }

    private sealed class FakeTmdbClient : ITmdbClient
    {
        public static readonly byte[] PosterBytes = [0xFF, 0xD8, 0xFF];

        public Dictionary<int, TmdbMovieDetails> Movies { get; } = [];

        public HashSet<int> FailingIds { get; } = [];

        public List<string> Calls { get; } = [];

        public bool IsConfigured { get; set; } = true;

        public Task<TmdbMovieDetails?> GetMovieAsync(int tmdbId, CancellationToken cancellationToken = default)
        {
            lock (Calls)
            {
                Calls.Add($"movie:{tmdbId}");
            }

            if (FailingIds.Contains(tmdbId))
            {
                throw new HttpRequestException("TMDb is down.", null, HttpStatusCode.ServiceUnavailable);
            }

            return Task.FromResult(Movies.GetValueOrDefault(tmdbId));
        }

        public Task<bool> IsApiKeyValidAsync(string apiKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<byte[]> DownloadPosterAsync(string posterPath, CancellationToken cancellationToken = default)
        {
            lock (Calls)
            {
                Calls.Add($"poster:{posterPath}");
            }

            return Task.FromResult(PosterBytes);
        }
    }
}

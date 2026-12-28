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
    private readonly AdjustableTimeProvider _timeProvider = new();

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
            329, "Jurassic Park", "Jurassic Park", 1993, 127, "Aventure, Science-Fiction", "Steven Spielberg", "Résumé", "/jurassic.jpg", false);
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

    [Fact]
    public async Task ACatalogMovieOutsideTheFolderNeverAsksTmdb()
    {
        var entry = new CatalogMovie("Q167726", 329, "Mon titre", null, 1993, 127, "Steven Spielberg", ["US"], "WORLD", ["action"]);
        await _repository.SaveCatalogChangesAsync(new CatalogChanges([entry], [], [], DateTimeOffset.UnixEpoch), CancellationToken);

        var result = await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        Assert.Equal((0, 0), (result.PostersSavedCount, result.WithoutPosterCount));
        Assert.Equal(0, await CreateUpdater(language: "en").RefreshExpiredAsync(cancellationToken: CancellationToken));
        Assert.Empty(_tmdbClient.Calls);
    }

    [Fact]
    public async Task RefreshExpiredAsync_BeforeTheLimit_DoesNothing()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        _tmdbClient.Calls.Clear();
        _timeProvider.Now += MetadataUpdater.RefreshAge - TimeSpan.FromDays(1);

        Assert.Equal(0, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));
        Assert.Empty(_tmdbClient.Calls);
    }

    [Fact]
    public async Task RefreshExpiredAsync_RenewsMetadataAndPosterOnceAndKeepsTheRankingAndCorrections()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        await _database.ExecuteAsync("""
            UPDATE movies SET for_children = 1;
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, updated_at) SELECT 1, id, 1520, 1, 1, '2026-01-10' FROM movies;
            """);
        _tmdbClient.Movies[329] = _tmdbClient.Movies[329] with { Overview = "Nouveau résumé", PosterPath = "/nouvelle.jpg" };
        _tmdbClient.CurrentPosterBytes = [1, 2, 3];
        _timeProvider.Now += MetadataUpdater.RefreshAge + TimeSpan.FromDays(1);
        var reports = new List<MetadataProgress>();

        Assert.Equal(1, await CreateUpdater().RefreshExpiredAsync(new SynchronousProgress(reports.Add), CancellationToken));

        var movie = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal(("Nouveau résumé", "/nouvelle.jpg", "329.jpg", true), (movie.Overview, movie.TmdbPosterPath, movie.PosterFileName, movie.ForChildren));
        Assert.Equal(_timeProvider.Now, movie.MetadataUpdatedAt);
        Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(Path.Combine(_paths.PostersDirectory, "329.jpg"), CancellationToken));
        Assert.Equal(1520, await _database.ExecuteScalarAsync("SELECT elo_rating FROM profile_movies;"));
        Assert.Equal(new MetadataProgress(1, 1), reports[^1]);

        _tmdbClient.Calls.Clear();
        Assert.Equal(0, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));
        Assert.Empty(_tmdbClient.Calls);
    }

    [Fact]
    public async Task RefreshExpiredAsync_WhenTmdbIsDown_KeepsEverythingAndStopsEarly()
    {
        var ids = Enumerable.Range(1000, 40).ToList();
        foreach (var id in ids)
        {
            _tmdbClient.Movies[id] = _tmdbClient.Movies[329] with { TmdbId = id, Title = $"Film {id}" };
        }

        await AddMoviesAsync([.. ids.Select(id => $"Film {id} (1993) [tmdbid={id}].mkv")]);
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        var before = (await _repository.GetAllAsync(CancellationToken)).Select(movie => (movie.Title, movie.PosterFileName, movie.MetadataUpdatedAt)).ToList();
        _tmdbClient.FailingIds.UnionWith(ids);
        _tmdbClient.Calls.Clear();
        _timeProvider.Now += TimeSpan.FromDays(200);

        Assert.Equal(0, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));

        Assert.InRange(_tmdbClient.Calls.Count, 5, 8);
        Assert.Equal(before, (await _repository.GetAllAsync(CancellationToken)).Select(movie => (movie.Title, movie.PosterFileName, movie.MetadataUpdatedAt)));
        Assert.Equal(40, Directory.GetFiles(_paths.PostersDirectory).Length);
    }

    [Fact]
    public async Task RefreshExpiredAsync_WhenTmdbHasNoPosterAnymore_KeepsTheCurrentOne()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        _tmdbClient.Movies[329] = _tmdbClient.Movies[329] with { PosterPath = null };
        _timeProvider.Now += TimeSpan.FromDays(200);

        Assert.Equal(1, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));

        Assert.Equal("329.jpg", Assert.Single(await _repository.GetAllAsync(CancellationToken)).PosterFileName);
        Assert.True(File.Exists(Path.Combine(_paths.PostersDirectory, "329.jpg")));
        Assert.Equal(0, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));
    }

    [Fact]
    public async Task RefreshExpiredAsync_KeepsLocalPosters()
    {
        _tmdbClient.Movies[329] = _tmdbClient.Movies[329] with { PosterPath = null };
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await File.WriteAllBytesAsync(Path.Combine(_moviesDirectory, "Jurassic Park (1993) [tmdbid=329]-poster.jpg"), [9, 8, 7], CancellationToken);
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        _tmdbClient.Movies[329] = _tmdbClient.Movies[329] with { PosterPath = "/nouvelle.jpg" };
        _tmdbClient.Calls.Clear();
        _timeProvider.Now += TimeSpan.FromDays(200);

        Assert.Equal(1, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));

        Assert.Equal(["movie:329"], _tmdbClient.Calls);
        Assert.StartsWith("local-", Assert.Single(await _repository.GetAllAsync(CancellationToken)).PosterFileName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefreshExpiredAsync_AfterALanguageChange_RenewsMetadataAndPosterOnce()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        Assert.Equal(0, await CreateUpdater(language: "fr").RefreshExpiredAsync(cancellationToken: CancellationToken));
        _tmdbClient.Movies[329] = _tmdbClient.Movies[329] with { Title = "English title", PosterPath = "/english.jpg" };
        _tmdbClient.CurrentPosterBytes = [1, 2, 3];

        Assert.Equal(1, await CreateUpdater(language: "en").RefreshExpiredAsync(cancellationToken: CancellationToken));

        var movie = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal(("English title", "en"), (movie.Title, movie.TmdbLanguage));
        Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(Path.Combine(_paths.PostersDirectory, "329.jpg"), CancellationToken));
        Assert.Equal(0, await CreateUpdater(language: "en").RefreshExpiredAsync(cancellationToken: CancellationToken));
        Assert.Equal(1, await CreateUpdater(language: "fr").RefreshExpiredAsync(cancellationToken: CancellationToken));
    }

    [Fact]
    public async Task RefreshExpiredAsync_WithDataOlderThanTheLanguageColumn_ConsidersItFrench()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        await _database.ExecuteAsync("UPDATE movies SET tmdb_language = NULL;");

        Assert.Equal(0, await CreateUpdater(language: "fr").RefreshExpiredAsync(cancellationToken: CancellationToken));
        Assert.Equal(1, await CreateUpdater(language: "en").RefreshExpiredAsync(cancellationToken: CancellationToken));
    }

    [Fact]
    public async Task UpdateAsync_ForAReceivedMovie_NeedsNoKeyAndRenewsItsPosterBeforeSixMonths()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await _database.ExecuteAsync("UPDATE movies SET file_name = 'import:1', catalog_id = 'import:2', tmdb_poster_path = '/jurassic.jpg', is_adult = 0;");
        _tmdbClient.IsConfigured = false;

        Assert.Equal(1, (await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken)).PostersSavedCount);
        Assert.Equal(0, (await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken)).PostersSavedCount);
        _timeProvider.Now += TimeSpan.FromDays(200);
        Assert.Equal(1, (await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken)).PostersSavedCount);

        Assert.Equal(["poster:/jurassic.jpg", "poster:/jurassic.jpg"], _tmdbClient.Calls);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("NULL")]
    public async Task UpdateAsync_ForAReceivedMovieNotKnownAsSafe_DownloadsNothing(string isAdult)
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await _database.ExecuteAsync($"UPDATE movies SET file_name = 'import:1', catalog_id = 'import:2', tmdb_poster_path = '/jurassic.jpg', is_adult = {isAdult};");
        _tmdbClient.IsConfigured = false;

        Assert.Equal(0, (await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken)).PostersSavedCount);
        Assert.Empty(_tmdbClient.Calls);
    }

    [Fact]
    public async Task UpdateAsync_ForAnAdultMovie_KeepsTheTitleWithoutPoster()
    {
        MarkAsAdult();
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");

        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        var movie = Assert.Single(await _repository.GetAllAsync(CancellationToken));
        Assert.Equal(("Jurassic Park", true, null, null), (movie.Title, movie.IsAdult, movie.TmdbPosterPath, movie.PosterFileName));
        Assert.Equal(["movie:329"], _tmdbClient.Calls);
        Assert.Empty(Directory.GetFiles(_paths.PostersDirectory));
        Assert.Equal(0, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));
    }

    [Fact]
    public async Task RefreshExpiredAsync_ChecksMoviesDownloadedBeforeTheFlagOnceAndRemovesAdultPosters()
    {
        _tmdbClient.Movies[330] = _tmdbClient.Movies[329] with { TmdbId = 330, Title = "Le Monde perdu" };
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv", "Le Monde perdu (1997) [tmdbid=330].mkv");
        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        await _database.ExecuteAsync("UPDATE movies SET is_adult = NULL;");
        MarkAsAdult();

        Assert.Equal(2, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));

        var movies = (await _repository.GetAllAsync(CancellationToken)).OrderBy(movie => movie.TmdbId).Select(movie => (movie.IsAdult, movie.PosterFileName));
        Assert.Equal([(true, null), (false, "330.jpg")], movies);
        Assert.Equal(["330.jpg"], Directory.GetFiles(_paths.PostersDirectory).Select(Path.GetFileName));
        Assert.Equal(0, await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken));
    }

    [Fact]
    public async Task AnAdultMovieKeepsThePosterPutBesideItsFile()
    {
        MarkAsAdult();
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await File.WriteAllBytesAsync(Path.Combine(_moviesDirectory, "Jurassic Park (1993) [tmdbid=329]-poster.jpg"), [9, 8, 7], CancellationToken);

        await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);
        await _database.ExecuteAsync("UPDATE movies SET is_adult = NULL;");
        await CreateUpdater().RefreshExpiredAsync(cancellationToken: CancellationToken);

        Assert.StartsWith("local-", Assert.Single(await _repository.GetAllAsync(CancellationToken)).PosterFileName, StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(_paths.PostersDirectory));
    }

    private void MarkAsAdult() => _tmdbClient.Movies[329] = _tmdbClient.Movies[329] with { IsAdult = true, PosterPath = null };

    [Fact]
    public async Task UpdateAsync_ForAReceivedMovieOfTheCatalog_KeepsTheEmbeddedPoster()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await _database.ExecuteAsync($"UPDATE movies SET file_name = '{ImportedMovieIds.Create()}', catalog_id = 'Q167726', is_in_catalog = 1, tmdb_poster_path = '/jurassic.jpg', is_adult = 0;");
        _tmdbClient.IsConfigured = false;

        Assert.Equal(0, (await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken)).PostersSavedCount);
        Assert.Empty(_tmdbClient.Calls);
    }

    [Fact]
    public async Task UpdateAsync_StopsAskingTmdbAfterRepeatedFailuresAndKeepsLocalPosters()
    {
        var ids = Enumerable.Range(1, 60).ToList();
        await AddMoviesAsync([.. ids.Select(id => $"Film {id} (2000) [tmdbid={id}].mkv"), "Local.mkv"]);
        await File.WriteAllBytesAsync(Path.Combine(_moviesDirectory, "Local-poster.jpg"), [1], CancellationToken);
        _tmdbClient.FailingIds.UnionWith(ids);

        var result = await CreateUpdater().UpdateAsync(cancellationToken: CancellationToken);

        Assert.InRange(_tmdbClient.Calls.Count, 5, 8);
        Assert.Equal((60, 1), (result.FailedCount, result.PostersSavedCount));
    }

    [Fact]
    public async Task UpdateAsync_ForAnImportedFolderMovie_DownloadsItsPosterWithoutAFolder()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        await _database.ExecuteAsync("UPDATE movies SET file_name = 'import:1', catalog_id = 'import:2', is_in_catalog = 0, is_present = 1;");
        var updater = new MetadataUpdater(_repository, _tmdbClient, new CineloSettings(), _paths, _timeProvider, NullLogger<MetadataUpdater>.Instance);

        var result = await updater.UpdateAsync(cancellationToken: CancellationToken);

        Assert.Equal((1, 1), (result.MetadataUpdatedCount, result.PostersSavedCount));
        Assert.True(File.Exists(Path.Combine(_paths.PostersDirectory, "329.jpg")));
    }

    [Fact]
    public async Task UpdateAsync_SavesPostersInTheChosenDirectory()
    {
        await AddMoviesAsync("Jurassic Park (1993) [tmdbid=329].mkv");
        var posters = Path.Combine(_database.Directory, "elsewhere");
        var paths = new CineloPaths(_database.Directory, posters);
        var updater = new MetadataUpdater(_repository, _tmdbClient, new CineloSettings(), paths, _timeProvider, NullLogger<MetadataUpdater>.Instance);

        await updater.UpdateAsync(cancellationToken: CancellationToken);

        Assert.True(File.Exists(Path.Combine(posters, "329.jpg")));
        Assert.False(Directory.Exists(_paths.PostersDirectory));
    }

    private async Task AddMoviesAsync(params string[] fileNames)
    {
        foreach (var fileName in fileNames)
        {
            await File.WriteAllBytesAsync(Path.Combine(_moviesDirectory, fileName), [], CancellationToken);
        }

        await new LibrarySynchronizer(_repository, TimeProvider.System).SynchronizeAsync(_moviesDirectory, CancellationToken);
    }

    private MetadataUpdater CreateUpdater(string language = "") => new(
        _repository,
        _tmdbClient,
        new CineloSettings { MoviesDirectory = _moviesDirectory, Language = language },
        _paths,
        _timeProvider,
        NullLogger<MetadataUpdater>.Instance);

    private sealed class AdjustableTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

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

        public byte[] CurrentPosterBytes { get; set; } = PosterBytes;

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
                throw new HttpRequestException("TMDB is down.", null, HttpStatusCode.ServiceUnavailable);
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

            return Task.FromResult(CurrentPosterBytes);
        }
    }
}

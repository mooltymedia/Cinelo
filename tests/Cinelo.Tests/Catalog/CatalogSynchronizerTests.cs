using Cinelo.Core.Catalog;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Library;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Tests.Data;

namespace Cinelo.Tests.Catalog;

public sealed class CatalogSynchronizerTests : IDisposable
{
    private const int TitanicTmdbId = 597;

    private readonly TemporaryDatabase _database = new();
    private readonly MutableTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));
    private readonly string _moviesDirectory;
    private readonly MovieRepository _movies;
    private readonly ProfileRepository _profiles;
    private readonly CatalogSynchronizer _catalog;
    private readonly LibrarySynchronizer _library;

    public CatalogSynchronizerTests()
    {
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, TimeProvider.System)
            .MigrateAsync()
            .GetAwaiter()
            .GetResult();

        _moviesDirectory = Path.Combine(_database.Directory, "Films");
        Directory.CreateDirectory(_moviesDirectory);
        _movies = new MovieRepository(_database.ConnectionFactory);
        _profiles = new ProfileRepository(_database.ConnectionFactory);
        _catalog = new CatalogSynchronizer(_movies, _profiles, _timeProvider);
        _library = new LibrarySynchronizer(_movies, _timeProvider);
    }

    public void Dispose() => _database.Dispose();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SynchronizeAsync_WhenNoProfileUsesTheCatalog_AddsNothing()
    {
        await SetSourceAsync(ProfileSource.Library);

        Assert.False(await _catalog.SynchronizeAsync(CancellationToken));

        Assert.Empty(await _movies.GetAllAsync(CancellationToken));
    }

    [Fact]
    public async Task SynchronizeAsync_OnNewInstallation_OffersTheCatalog()
    {
        Assert.True(await _catalog.SynchronizeAsync(CancellationToken));

        var profile = Assert.Single(await _profiles.GetAllAsync(CancellationToken));
        var movies = await _movies.GetForProfileAsync(profile, CancellationToken);
        Assert.Equal(ProfileSource.Catalog, profile.Source);
        Assert.Equal(292, movies.Count);
        Assert.All(movies, movie => Assert.True(movie.CanDuel));
        Assert.Equal(0, await _movies.CountPresentAsync(CancellationToken));
    }

    [Fact]
    public async Task SynchronizeAsync_SecondRun_ChangesNothing()
    {
        await _catalog.SynchronizeAsync(CancellationToken);
        _timeProvider.Advance(TimeSpan.FromDays(1));

        await _catalog.SynchronizeAsync(CancellationToken);

        Assert.All(await _movies.GetAllAsync(CancellationToken), movie => Assert.Equal(movie.CreatedAt, movie.UpdatedAt));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SynchronizeAsync_LinksFilesNamedInEnglish(bool catalogFirst)
    {
        CreateFiles("Jaws (1975).mkv");

        if (catalogFirst)
        {
            await _catalog.SynchronizeAsync(CancellationToken);
            await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
        }
        else
        {
            await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
            await _catalog.SynchronizeAsync(CancellationToken);
        }

        var movies = await _movies.GetAllAsync(CancellationToken);
        Assert.Equal(292, movies.Count);
        Assert.Equal("Q189505", Assert.Single(movies, movie => movie.FileName is not null).CatalogId);
    }

    [Fact]
    public async Task SynchronizeAsync_LinksLibraryMoviesWithoutChangingThem()
    {
        await SetSourceAsync(ProfileSource.Library);
        CreateFiles("Mon Titanic (1997) [tmdbid=597].mkv", "Un film à moi (2020).mkv", "Casablanca (1942).mkv");
        await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
        var before = await _movies.GetForProfileAsync(await GetProfileAsync(), CancellationToken);
        await _profiles.AddAsync("Invité", ProfileSource.Both, _timeProvider.GetUtcNow(), CancellationToken);

        await _catalog.SynchronizeAsync(CancellationToken);

        var profiles = await _profiles.GetAllAsync(CancellationToken);
        var library = await _movies.GetForProfileAsync(profiles[0], CancellationToken);
        Assert.Equal(
            before.Select(movie => (movie.Id, movie.Title, movie.TmdbId, movie.FileName, movie.Director, movie.IsPresent)),
            library.Select(movie => (movie.Id, movie.Title, movie.TmdbId, movie.FileName, movie.Director, movie.IsPresent)));
        Assert.Equal(293, (await _movies.GetForProfileAsync(profiles[1], CancellationToken)).Count);
        Assert.Single(await _movies.GetAllAsync(CancellationToken), movie => movie.Title == "Casablanca");
    }

    [Fact]
    public async Task LibrarySynchronization_LinksCatalogMoviesAndKeepsTheirRanking()
    {
        await _catalog.SynchronizeAsync(CancellationToken);
        var titanic = Assert.Single(await _movies.GetAllAsync(CancellationToken), movie => movie.TmdbId == TitanicTmdbId);
        await _database.ExecuteAsync($"INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, updated_at) VALUES (1, {titanic.Id}, 1612, 9, '2026-12-22T10:00:00Z');");
        CreateFiles("Titanic (1997) [tmdbid=597].mkv", "Casablanca (1942).mkv", "Un film à moi (2020).mkv");

        var first = await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
        var second = await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
        await _catalog.SynchronizeAsync(CancellationToken);

        Assert.Equal((3, 0, 0, 0), (first.AddedCount, first.UpdatedCount, first.ReturnedCount, first.MissingCount));
        Assert.Equal((0, 0, 0, 0), (second.AddedCount, second.UpdatedCount, second.ReturnedCount, second.MissingCount));
        Assert.Equal(293, (await _movies.GetAllAsync(CancellationToken)).Count);
        var linked = Assert.Single(await _movies.GetForProfileAsync(await GetProfileAsync(), CancellationToken), movie => movie.TmdbId == TitanicTmdbId);
        Assert.Equal((titanic.Id, 1612, 9), (linked.Id, linked.EloRating, linked.DuelCount));
        Assert.NotNull(linked.FileName);
    }

    [Fact]
    public async Task GetForProfileAsync_WhenFileIsMissing_KeepsTheMovieOnlyForTheCatalog()
    {
        CreateFiles("Titanic (1997) [tmdbid=597].mkv", "Un film à moi (2020).mkv");
        await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
        await _catalog.SynchronizeAsync(CancellationToken);
        File.Delete(Path.Combine(_moviesDirectory, "Titanic (1997) [tmdbid=597].mkv"));
        await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.False(await CanDuelAsync(ProfileSource.Library));
        Assert.True(await CanDuelAsync(ProfileSource.Catalog));
        Assert.True(await CanDuelAsync(ProfileSource.Both));
    }

    [Fact]
    public async Task SynchronizeAsync_WhenTheCatalogIsNoLongerUsed_RetiresItsMovies()
    {
        await _catalog.SynchronizeAsync(CancellationToken);
        await SetSourceAsync(ProfileSource.Library);

        Assert.False(await _catalog.SynchronizeAsync(CancellationToken));
        Assert.DoesNotContain(await _movies.GetAllAsync(CancellationToken), movie => movie.IsInCatalog);

        await SetSourceAsync(ProfileSource.Catalog);
        await _catalog.SynchronizeAsync(CancellationToken);
        Assert.Equal(292, (await _movies.GetAllAsync(CancellationToken)).Count(movie => movie.IsInCatalog));
    }

    [Fact]
    public async Task GetForProfileAsync_HidesWithdrawnMoviesAndKeepsTheirDuels()
    {
        await _catalog.SynchronizeAsync(CancellationToken);
        var titanic = Assert.Single(await _movies.GetAllAsync(CancellationToken), movie => movie.TmdbId == TitanicTmdbId);
        await _database.ExecuteAsync($"""
            INSERT INTO movies (id, tmdb_id, catalog_id, title, release_year, is_present, is_in_catalog, created_at, updated_at)
            VALUES (5000, 111, 'Q47075', 'Scarface', 1983, 0, 1, '2026-12-22', '2026-12-22');
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, updated_at)
            VALUES (1, 5000, 1520, 1, 1, '2026-12-22'), (1, {titanic.Id}, 1480, 1, 0, '2026-12-22');
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (1, 5000, {titanic.Id}, 5000, 1500, 1500, 1520, 1480, '2026-12-22');
            """);

        await AssertHiddenAsync();
        await _catalog.SynchronizeAsync(CancellationToken);
        await AssertHiddenAsync();

        Assert.Equal(1, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM duels;"));
        Assert.Equal(1520, await _database.ExecuteScalarAsync("SELECT elo_rating FROM profile_movies WHERE movie_id = 5000;"));

        async Task AssertHiddenAsync()
        {
            foreach (var source in Enum.GetValues<ProfileSource>())
            {
                Assert.DoesNotContain(await GetForAsync(source), movie => movie.Id == 5000);
            }

            Assert.Equal(1480, (await GetForAsync(ProfileSource.Catalog)).Single(movie => movie.Id == titanic.Id).EloRating);
        }
    }

    [Fact]
    public async Task GetForProfileAsync_KeepsWithdrawnMoviesOfTheFolderWhileTheirFileIsThere()
    {
        CreateFiles("Scarface (1983) [tmdbid=111].mkv", "Un film à moi (2020).mkv");
        await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
        await _catalog.SynchronizeAsync(CancellationToken);

        Assert.Contains(await GetForAsync(ProfileSource.Library), movie => movie is { TmdbId: 111, CanDuel: true });
        Assert.Contains(await GetForAsync(ProfileSource.Both), movie => movie is { TmdbId: 111, CanDuel: true });
        Assert.DoesNotContain(await GetForAsync(ProfileSource.Catalog), movie => movie.TmdbId == 111);

        File.Delete(Path.Combine(_moviesDirectory, "Scarface (1983) [tmdbid=111].mkv"));
        await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);

        Assert.DoesNotContain(await GetForAsync(ProfileSource.Library), movie => movie.TmdbId == 111);
        Assert.DoesNotContain(await GetForAsync(ProfileSource.Both), movie => movie.TmdbId == 111);
    }

    [Fact]
    public async Task GetForProfileAsync_HidesFolderMoviesTmdbMarksAsAdult()
    {
        CreateFiles("Un film à moi (2020).mkv", "Un autre (2021).mkv", "Un dernier (2022).mkv");
        await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
        await _database.ExecuteAsync("UPDATE movies SET is_adult = 1 WHERE title = 'Un autre'; UPDATE movies SET is_adult = 0 WHERE title = 'Un dernier';");

        Assert.Equal(["Un dernier", "Un film à moi"], (await GetForAsync(ProfileSource.Library)).Select(movie => movie.Title).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(await GetForAsync(ProfileSource.Both), movie => movie.Title == "Un autre");
    }

    private async Task<bool> CanDuelAsync(ProfileSource source) =>
        (await GetForAsync(source))
            .Single(movie => movie.TmdbId == TitanicTmdbId)
            .CanDuel;

    private Task<IReadOnlyList<Movie>> GetForAsync(ProfileSource source) =>
        _movies.GetForProfileAsync(new Profile { Id = 1, Name = "Moi", Source = source }, CancellationToken);

    private async Task<Profile> GetProfileAsync() => (await _profiles.GetAllAsync(CancellationToken))[0];

    private Task SetSourceAsync(ProfileSource source) =>
        _profiles.UpdateAsync(1, "Moi", source, _timeProvider.GetUtcNow(), CancellationToken);

    private void CreateFiles(params string[] fileNames)
    {
        foreach (var fileName in fileNames)
        {
            File.WriteAllBytes(Path.Combine(_moviesDirectory, fileName), []);
        }
    }
}

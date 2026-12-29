using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Data.Migrations;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Profiles;
using MooltyMovie.Tests.Data;

namespace MooltyMovie.Tests.Catalog;

public sealed class CatalogSynchronizerTests : IDisposable
{
    private const string Titanic = "Q44578";

    private readonly TemporaryDatabase _database = new();
    private readonly MutableTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));
    private readonly MovieRepository _movies;
    private readonly CatalogSynchronizer _catalog;

    public CatalogSynchronizerTests()
    {
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, TimeProvider.System)
            .MigrateAsync()
            .GetAwaiter()
            .GetResult();

        _movies = new MovieRepository(_database.ConnectionFactory);
        _catalog = new CatalogSynchronizer(_movies, _timeProvider);
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task SynchronizeAsync_OnNewInstallation_OffersTheCatalog()
    {
        await _catalog.SynchronizeAsync(CancellationToken);

        Assert.Equal(389, (await _movies.GetForProfileAsync(Profile.Default, CancellationToken)).Count);
    }

    [Theory]
    [InlineData(MovieSelection.World, 289)]
    [InlineData(MovieSelection.French, 389)]
    [InlineData(MovieSelection.English, 407)]
    public async Task GetForProfileAsync_OffersTheMoviesOfTheSelection(MovieSelection selection, int expected)
    {
        await _catalog.SynchronizeAsync(CancellationToken);

        var movies = await _movies.GetForProfileAsync(new Profile { Id = 1, Name = "Moi", MovieSelection = selection }, CancellationToken);

        Assert.Equal(expected, movies.Count);
        Assert.All(movies, movie => Assert.True(movie.IsPlayable));
        Assert.All(movies, movie => Assert.Equal(selection, movie.Selection));
    }

    [Fact]
    public async Task GetForProfileAsync_KeepsJudgedMoviesOfAnotherSelectionOutOfDuels()
    {
        await _catalog.SynchronizeAsync(CancellationToken);
        await _database.ExecuteAsync("""
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, updated_at)
            SELECT 1, id, 1600, 3, '2026-12-22' FROM movies WHERE region = 'FR' ORDER BY id LIMIT 1;
            """);

        var movies = await _movies.GetForProfileAsync(new Profile { Id = 1, Name = "Moi", MovieSelection = MovieSelection.English }, CancellationToken);

        var judged = Assert.Single(movies, movie => !movie.IsPlayable);
        Assert.Equal((408, "FR", 1600, 3), (movies.Count, judged.Region, judged.EloRating, judged.DuelCount));
    }

    [Fact]
    public async Task SynchronizeAsync_SecondRun_ChangesNothing()
    {
        const string sql = "SELECT id || '|' || catalog_id || '|' || title || '|' || created_at || '|' || updated_at FROM movies ORDER BY id;";
        await _catalog.SynchronizeAsync(CancellationToken);
        var before = await _database.QueryStringsAsync(sql);
        _timeProvider.Advance(TimeSpan.FromDays(1));

        await _catalog.SynchronizeAsync(CancellationToken);

        Assert.Equal(before, await _database.QueryStringsAsync(sql));
    }

    [Fact]
    public async Task SynchronizeAsync_CompletesAKnownMovieAndKeepsItsRanking()
    {
        await _database.ExecuteAsync($"""
            INSERT INTO movies (id, catalog_id, title, is_in_catalog, created_at, updated_at) VALUES (7, '{Titanic}', '{Titanic}', 0, '2026-12-20', '2026-12-20');
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, updated_at) VALUES (1, 7, 1612, 9, '2026-12-20');
            """);

        await _catalog.SynchronizeAsync(CancellationToken);

        var movies = await _movies.GetForProfileAsync(Profile.Default, CancellationToken);
        var titanic = Assert.Single(movies, movie => movie.CatalogId == Titanic);
        Assert.Equal(389, movies.Count);
        Assert.Equal((7, "Titanic", 1612, 9), (titanic.Id, titanic.Title, titanic.EloRating, titanic.DuelCount));
    }

    [Fact]
    public async Task SynchronizeAsync_HidesWithdrawnMoviesAndKeepsTheirDuels()
    {
        await _catalog.SynchronizeAsync(CancellationToken);
        await _database.ExecuteAsync("""
            INSERT INTO movies (id, catalog_id, title, release_year, is_in_catalog, created_at, updated_at)
            VALUES (5000, 'Q47075', 'Scarface', 1983, 1, '2026-12-22', '2026-12-22');
            INSERT INTO profile_movies (profile_id, movie_id, elo_rating, duel_count, win_count, updated_at)
            VALUES (1, 5000, 1520, 1, 1, '2026-12-22'), (1, 1, 1480, 1, 0, '2026-12-22');
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            VALUES (1, 5000, 1, 5000, 1500, 1500, 1520, 1480, '2026-12-22');
            """);

        await _catalog.SynchronizeAsync(CancellationToken);

        var movies = await _movies.GetForProfileAsync(Profile.Default, CancellationToken);
        Assert.DoesNotContain(movies, movie => movie.Id == 5000);
        Assert.Equal(1480, movies.Single(movie => movie.Id == 1).EloRating);
        Assert.Equal(1, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM duels;"));
        Assert.Equal(1520, await _database.ExecuteScalarAsync("SELECT elo_rating FROM profile_movies WHERE movie_id = 5000;"));
    }
}

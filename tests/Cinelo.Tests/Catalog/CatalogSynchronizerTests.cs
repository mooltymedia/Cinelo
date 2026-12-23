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
        Assert.Equal(302, movies.Count);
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
        Assert.Equal(302, movies.Count);
        Assert.Equal("Q189505", Assert.Single(movies, movie => movie.FileName is not null).CatalogId);
    }

    [Fact]
    public async Task SynchronizeAsync_LinksLibraryMoviesWithoutChangingThem()
    {
        await SetSourceAsync(ProfileSource.Library);
        CreateFiles("Mon Titanic (1997) [tmdbid=597].mkv", "Un film à moi (2020).mkv", "Casablanca (1942).mkv");
        await _library.SynchronizeAsync(_moviesDirectory, CancellationToken);
        var before = await _movies.GetForProfileAsync(await GetProfileAsync(), CancellationToken);
        await _profiles.AddAsync("Invité", ProfileKind.General, ProfileSource.Both, _timeProvider.GetUtcNow(), CancellationToken);

        await _catalog.SynchronizeAsync(CancellationToken);

        var profiles = await _profiles.GetAllAsync(CancellationToken);
        var library = await _movies.GetForProfileAsync(profiles[0], CancellationToken);
        Assert.Equal(
            before.Select(movie => (movie.Id, movie.Title, movie.TmdbId, movie.FileName, movie.Director, movie.IsForChildren, movie.IsPresent)),
            library.Select(movie => (movie.Id, movie.Title, movie.TmdbId, movie.FileName, movie.Director, movie.IsForChildren, movie.IsPresent)));
        Assert.Equal(303, (await _movies.GetForProfileAsync(profiles[1], CancellationToken)).Count);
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
        Assert.Equal(303, (await _movies.GetAllAsync(CancellationToken)).Count);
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
        Assert.Equal(302, (await _movies.GetAllAsync(CancellationToken)).Count(movie => movie.IsInCatalog));
    }

    [Fact]
    public async Task GetForProfileAsync_UsesCatalogThemesForChildProfiles()
    {
        await _catalog.SynchronizeAsync(CancellationToken);

        var child = await _movies.GetForProfileAsync(CreateProfile(ProfileKind.Child), CancellationToken);

        Assert.Contains(child, movie => movie.Title == "Ratatouille");
        Assert.DoesNotContain(child, movie => movie.Title == "Shining");
    }

    private async Task<bool> CanDuelAsync(ProfileSource source) =>
        (await _movies.GetForProfileAsync(new Profile { Id = 1, Name = "Moi", Source = source }, CancellationToken))
            .Single(movie => movie.TmdbId == TitanicTmdbId)
            .CanDuel;

    private static Profile CreateProfile(ProfileKind kind) => new() { Id = 1, Name = "Moi", Kind = kind, Source = ProfileSource.Catalog };

    private async Task<Profile> GetProfileAsync() => (await _profiles.GetAllAsync(CancellationToken))[0];

    private Task SetSourceAsync(ProfileSource source) =>
        _profiles.UpdateAsync(1, "Moi", ProfileKind.General, source, _timeProvider.GetUtcNow(), CancellationToken);

    private void CreateFiles(params string[] fileNames)
    {
        foreach (var fileName in fileNames)
        {
            File.WriteAllBytes(Path.Combine(_moviesDirectory, fileName), []);
        }
    }
}

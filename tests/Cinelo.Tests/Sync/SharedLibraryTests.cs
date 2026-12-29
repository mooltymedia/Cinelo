using Cinelo.Core.Library;
using Cinelo.Core.Movies;
using Cinelo.Core.Sync;
using Cinelo.Core.Tmdb;

namespace Cinelo.Tests.Sync;

public sealed class SharedLibraryTests
{
    private const string Titanic = "Titanic (1997) [tmdbid=597].mkv";
    private const string Holidays = "Vacances (2011).mp4";
    private const string Rare = "Film rare (1950) [tmdbid=999999].mkv";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ThePhoneReceivesTheFolderMoviesEvenWithoutADuel()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1, Titanic, Holidays, Rare);
        using var phone = await CreateAsync(server, 2);
        await phone.UseCatalogAsync();

        await phone.LinkAsync(computer);

        Assert.Equal(["Film rare", "Titanic", "Vacances"], await ReadAvailableAsync(phone));
        Assert.Equal(await ReadAvailableAsync(computer), await ReadAvailableAsync(phone));
        await phone.PlayAsync(4);
        await phone.SyncAsync();
        await computer.SyncAsync();
        Assert.Equal(4, await computer.Duels.CountDecidedAsync((await computer.GetProfileAsync("Moi")).Id, CancellationToken));
    }

    [Fact]
    public async Task AddedAndRemovedMoviesFollow()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1, Titanic, Holidays);
        using var phone = await CreateAsync(server, 2);
        await phone.LinkAsync(computer);
        var changes = new List<long>();
        phone.Service.RemoteChangesApplied += (_, change) => changes.AddRange(change.ProfileIds);

        await ScanAsync(computer, Holidays, Rare);
        await computer.SyncAsync();
        await phone.SyncAsync();

        Assert.Equal(["Film rare", "Vacances"], await ReadAvailableAsync(phone));
        Assert.Equal([(await phone.GetProfileAsync("Moi")).Id], changes);

        await ScanAsync(computer, Titanic, Holidays, Rare);
        await computer.SyncAsync();
        await phone.SyncAsync();
        Assert.Equal(["Film rare", "Titanic", "Vacances"], await ReadAvailableAsync(phone));
        Assert.Equal(3, await phone.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies"));
    }

    [Fact]
    public async Task DetailsFoundLaterFollow()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1, Rare);
        using var phone = await CreateAsync(server, 2);
        await phone.LinkAsync(computer);

        await computer.Movies.SaveMetadataAsync(
            1,
            new TmdbMovieDetails(TmdbId: 999999, Title: "Le film rare", OriginalTitle: null, ReleaseYear: 1950, RuntimeMinutes: 90, Genres: "Familial", Director: "Quelqu'un", Overview: null, PosterPath: "/rare.jpg", IsAdult: false),
            computer.Time.GetUtcNow(),
            CancellationToken);
        await computer.SyncAsync();
        await phone.SyncAsync();

        Assert.Equal(["Le film rare|90|Quelqu'un|Familial|/rare.jpg"], await phone.Database.QueryStringsAsync(
            "SELECT title || '|' || runtime_minutes || '|' || director || '|' || genres || '|' || tmdb_poster_path FROM movies"));
    }

    [Fact]
    public async Task ThePosterOfAMovieFollowsOnlyWhenItIsKnownNotForAdults()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1, Rare);
        using var phone = await CreateAsync(server, 2);
        await computer.Database.ExecuteAsync("UPDATE movies SET tmdb_poster_path = '/rare.jpg', poster_file_name = '999999.jpg';");
        await phone.LinkAsync(computer);
        Assert.Equal(["Film rare|?|-|-"], await ReadPosterAsync(phone));

        await SaveAsync(false, "/rare.jpg");
        Assert.Equal(["Film rare|0|/rare.jpg|-"], await ReadPosterAsync(phone));

        await phone.Database.ExecuteAsync("UPDATE movies SET poster_file_name = '999999.jpg';");
        await SaveAsync(true, null);
        Assert.Equal(["Film rare|1|-|-"], await ReadPosterAsync(phone));

        async Task SaveAsync(bool isAdult, string? posterPath)
        {
            computer.Time.Advance(TimeSpan.FromMinutes(1));
            await computer.Movies.SaveMetadataAsync(
                1,
                new TmdbMovieDetails(999999, "Film rare", null, 1950, 90, null, null, null, posterPath, isAdult),
                computer.Time.GetUtcNow(),
                CancellationToken);
            await computer.SyncAsync();
            await phone.SyncAsync();
        }
    }

    [Fact]
    public async Task AMovieTmdbMarksAsAdultDisappearsOnEveryDevice()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1, Titanic, Rare, Holidays);
        using var other = await CreateAsync(server, 2, Titanic);
        using var phone = await CreateAsync(server, 3);
        await computer.PlayAsync(6);
        await other.LinkAsync(computer);
        await phone.LinkAsync(computer);
        await computer.Database.ExecuteAsync("UPDATE profiles SET source = 'both', updated_at = '2026-12-30T10:00:00Z';");
        await computer.SyncAsync();
        await other.SyncAsync();
        await phone.SyncAsync();
        foreach (var device in new[] { computer, other, phone })
        {
            Assert.Contains(999999, await ReadIdsAsync(device));
        }

        await computer.Movies.SaveMetadataAsync(
            await computer.Database.ExecuteScalarAsync("SELECT id FROM movies WHERE tmdb_id = 999999"),
            new TmdbMovieDetails(999999, "Film rare", null, 1950, 90, null, null, null, null, true),
            computer.Time.GetUtcNow(),
            CancellationToken);
        await computer.SyncAsync();
        await other.SyncAsync();
        await phone.SyncAsync();

        foreach (var device in new[] { computer, other, phone })
        {
            Assert.DoesNotContain(999999, await ReadIdsAsync(device));
            Assert.Equal(6, (await device.ReadDuelsAsync()).Count);
        }

        static async Task<List<int?>> ReadIdsAsync(SyncDevice device) =>
            [.. (await device.Movies.GetForProfileAsync(await device.GetProfileAsync("Moi"), CancellationToken)).Select(movie => movie.TmdbId)];
    }

    [Fact]
    public async Task APosterSentByAnOlderVersionIsIgnored()
    {
        using var phone = new SyncDevice(1);

        await phone.Store.MergeAsync(
            [
                new SyncRecord
                {
                    Entity = SyncRecord.Movie,
                    Id = "movie-1",
                    Title = "Film rare",
                    TmdbId = 999999,
                    TmdbPosterPath = "/rare.jpg",
                    InLibrary = true,
                    LibraryUpdatedAt = phone.Time.GetUtcNow(),
                },
            ],
            CancellationToken);

        Assert.Equal(["Film rare|?|-|-"], await ReadPosterAsync(phone));
    }

    private static Task<List<string>> ReadPosterAsync(SyncDevice device) => device.Database.QueryStringsAsync(
        "SELECT title || '|' || COALESCE(is_adult, '?') || '|' || COALESCE(tmdb_poster_path, '-') || '|' || COALESCE(poster_file_name, '-') FROM movies");

    [Fact]
    public async Task AComputerWithItsOwnFolderKeepsIt()
    {
        await using var server = await LocalServer.StartAsync();
        using var first = await CreateAsync(server, 1, Titanic, Holidays);
        using var second = await CreateAsync(server, 2, Titanic, Rare);
        using var phone = await CreateAsync(server, 3);
        await second.LinkAsync(first);
        await first.SyncAsync();
        await second.SyncAsync();
        await phone.LinkAsync(first);

        Assert.Equal(["Titanic", "Vacances"], await ReadAvailableAsync(first));
        Assert.Equal(["Film rare", "Titanic"], await ReadAvailableAsync(second));
        Assert.Equal(["Film rare", "Titanic", "Vacances"], await ReadAvailableAsync(phone));

        await ScanAsync(second, Rare);
        for (var round = 0; round < 3; round++)
        {
            await second.SyncAsync();
            await first.SyncAsync();
            await phone.SyncAsync();
        }

        Assert.Equal(["Titanic", "Vacances"], await ReadAvailableAsync(first));
        Assert.Equal(["Film rare"], await ReadAvailableAsync(second));
        Assert.Equal(["Film rare", "Titanic", "Vacances"], await ReadAvailableAsync(phone));
        Assert.Equal(0, await first.Store.CountPendingAsync(CancellationToken));
        Assert.Equal(0, await second.Store.CountPendingAsync(CancellationToken));
    }

    [Fact]
    public async Task ANewComputerRecognisesItsFolderAndRemovesNothingElsewhere()
    {
        await using var server = await LocalServer.StartAsync();
        using var old = await CreateAsync(server, 1, Titanic, Holidays, Rare);
        using var replacement = await CreateAsync(server, 2);
        await old.PlayAsync(6);
        await replacement.LinkAsync(old);
        Assert.Equal(3, (await ReadAvailableAsync(replacement)).Count);

        await ScanAsync(replacement, Titanic, Holidays);
        await replacement.SyncAsync();
        await old.SyncAsync();

        Assert.Equal(["Titanic", "Vacances"], await ReadAvailableAsync(replacement));
        Assert.Equal(3, await replacement.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies"));
        Assert.Equal(["Film rare", "Titanic", "Vacances"], await ReadAvailableAsync(old));
        Assert.Equal(3, await old.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies WHERE in_library = 1"));
    }

    [Fact]
    public async Task ChangesMadeWhileUnlinkedAreFoundAgain()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1, Titanic, Holidays);
        using var phone = await CreateAsync(server, 2);
        await phone.LinkAsync(computer);
        await computer.Service.LeaveAsync(CancellationToken);
        await ScanAsync(computer, Holidays, Rare);

        await computer.LinkAsync(phone);
        await computer.SyncAsync();
        await phone.SyncAsync();

        Assert.Equal(["Film rare", "Vacances"], await ReadAvailableAsync(phone));
    }

    private static async Task<SyncDevice> CreateAsync(LocalServer server, int seed, params string[] fileNames)
    {
        var device = new SyncDevice(seed);
        if (fileNames.Length > 0)
        {
            await device.AddLibraryAsync(fileNames);
        }

        await device.ConnectAsync(server.CreateClient());
        return device;
    }

    private static async Task ScanAsync(SyncDevice device, params string[] fileNames)
    {
        device.Time.Advance(TimeSpan.FromMinutes(1));
        var directory = Directory.CreateDirectory(Path.Combine(device.Database.Directory, $"Films {Guid.NewGuid():N}")).FullName;
        foreach (var fileName in fileNames)
        {
            await File.WriteAllTextAsync(Path.Combine(directory, fileName), string.Empty, CancellationToken);
        }

        await new LibrarySynchronizer(device.Movies, device.Time).SynchronizeAsync(directory, CancellationToken);
    }

    private static async Task<List<string>> ReadAvailableAsync(SyncDevice device) =>
        [.. (await device.Movies.GetForProfileAsync(await device.GetProfileAsync("Moi"), CancellationToken))
            .Where(movie => movie.IsPresent)
            .Select(movie => movie.Title)
            .Order(StringComparer.Ordinal)];
}

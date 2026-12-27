using System.Text;
using Cinelo.Core.Catalog;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Duels;
using Cinelo.Core.Exchange;
using Cinelo.Core.Library;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Tests.Data;

namespace Cinelo.Tests.Exchange;

public sealed class ProfileExchangeTests : IDisposable
{
    private const string FiguresSql =
        """
        SELECT m.title || '|' || p.elo_rating || '|' || p.duel_count || '|' || p.win_count || '|' || COALESCE(p.exclusion_reason, '') || '|' || COALESCE(p.last_duel_at, '')
        FROM profile_movies p JOIN movies m ON m.id = p.movie_id JOIN profiles f ON f.id = p.profile_id WHERE f.name = 'Moi' ORDER BY m.title
        """;

    private const string DuelsSql =
        """
        SELECT l.title || '|' || r.title || '|' || COALESCE(w.title, '') || '|' || d.left_elo_before || '|' || d.right_elo_before || '|' || d.left_elo_after || '|' || d.right_elo_after || '|' || d.created_at
        FROM duels d JOIN movies l ON l.id = d.left_movie_id JOIN movies r ON r.id = d.right_movie_id LEFT JOIN movies w ON w.id = d.winner_movie_id
        JOIN profiles f ON f.id = d.profile_id WHERE f.name = 'Moi' ORDER BY d.id
        """;

    private readonly Device _computer = new();
    private readonly Device _phone = new();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _computer.Dispose();
        _phone.Dispose();
    }

    [Fact]
    public async Task RoundTripThroughPhoneKeepsEveryDuelAndFigure()
    {
        await _computer.AddLibraryAsync("Titanic (1997) [tmdbid=597].mkv", "Gladiator (2000).mkv", "Vacances (2011).mp4", "Film rare (1950) [tmdbid=999999].mkv");
        await _computer.PlayAsync(12);
        await _computer.Movies.SetExclusionAsync(1, 3, MovieExclusion.NotSeen, _computer.Time.GetUtcNow(), CancellationToken);
        await _computer.Movies.SetForChildrenAsync(3, true, _computer.Time.GetUtcNow(), CancellationToken);
        await _phone.UseCatalogAsync();
        var figures = await _computer.Database.QueryStringsAsync(FiguresSql);
        var duels = await _computer.Database.QueryStringsAsync(DuelsSql);

        await _phone.ImportAsync(await _computer.ExportAsync(1), includeLibrary: true);

        Assert.Equal(12, duels.Count);
        Assert.Equal(duels, await _phone.Database.QueryStringsAsync(DuelsSql));
        Assert.Equal(0, await _phone.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies WHERE catalog_id = 'import:' OR (is_in_catalog = 1 AND catalog_id LIKE 'import:%')"));
        Assert.Equal(2, await _phone.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies WHERE is_in_catalog = 0"));

        await _computer.ImportAsync(await _phone.ExportAsync(1));

        Assert.Equal(figures, await _computer.Database.QueryStringsAsync(FiguresSql));
        Assert.Equal(duels, await _computer.Database.QueryStringsAsync(DuelsSql));
        Assert.Equal(4, await _computer.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies"));
        Assert.Equal(1, await _computer.Database.ExecuteScalarAsync("SELECT for_children FROM movies WHERE id = 3"));
    }

    [Fact]
    public async Task UnknownMoviesStayHiddenUntilTheirFileArrives()
    {
        await _computer.AddLibraryAsync("Film rare (1950) [tmdbid=999999].mkv", "Vacances (2011).mp4");
        await _computer.PlayAsync(1);
        await _phone.UseCatalogAsync();
        await _phone.ImportAsync(await _computer.ExportAsync(1));

        var hidden = (await _phone.Movies.GetForProfileAsync(await _phone.GetProfileAsync(), CancellationToken)).Where(movie => movie.DuelCount > 0).ToList();
        Assert.Equal(2, hidden.Count);
        Assert.DoesNotContain(hidden, movie => movie.CanDuel);

        await _phone.AddLibraryAsync("Film rare (1950) [tmdbid=999999].mkv", "Vacances (2011).mp4");

        var library = new Profile { Id = 1, Name = "Moi", Source = ProfileSource.Library };
        var movies = await _phone.Movies.GetForProfileAsync(library, CancellationToken);
        Assert.Equal(2, movies.Count);
        Assert.All(movies, movie => Assert.True(movie is { CanDuel: true, DuelCount: 1 }));
    }

    [Fact]
    public async Task ReplacingKeepsOtherProfilesAndSavesABackup()
    {
        await _computer.AddLibraryAsync("A (2001) [tmdbid=1].mkv", "B (2002) [tmdbid=2].mkv");
        await _computer.PlayAsync(3);
        var file = await _computer.ExportAsync(1);
        await _computer.PlayAsync(2);
        var other = await _computer.Profiles.AddAsync("Autre", ProfileKind.General, ProfileSource.Library, _computer.Time.GetUtcNow(), CancellationToken);
        await _computer.PlayAsync(4, other);

        var id = await _computer.ImportAsync(file);

        Assert.Equal(1, id);
        Assert.Equal(3, await _computer.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.Equal(4, await _computer.Duels.CountDecidedAsync(other.Id, CancellationToken));
        var backup = Assert.Single(Directory.GetFiles(_computer.Database.BackupsDirectory, "*.cinelo"));
        await using var stream = File.OpenRead(backup);
        Assert.Equal(5, (await _computer.Exchange.ReadAsync(stream, CancellationToken)).DecidedDuelCount);
    }

    [Fact]
    public async Task ResettingClearsOnlyThatRankingAndKeepsExclusions()
    {
        await _computer.AddLibraryAsync("A (2001) [tmdbid=1].mkv", "B (2002) [tmdbid=2].mkv", "C (2003) [tmdbid=3].mkv");
        await _computer.PlayAsync(6);
        await _computer.Movies.SetExclusionAsync(1, 3, MovieExclusion.NotSeen, _computer.Time.GetUtcNow(), CancellationToken);
        var other = await _computer.Profiles.AddAsync("Autre", ProfileKind.General, ProfileSource.Library, _computer.Time.GetUtcNow(), CancellationToken);
        await _computer.PlayAsync(4, other);
        var figures = await _computer.Database.QueryStringsAsync(FiguresSql);

        await _computer.Exchange.SaveBackupAsync(1, "Moi", CancellationToken);
        await _computer.Profiles.ResetRankingAsync(1, _computer.Time.GetUtcNow(), CancellationToken);

        Assert.Equal(0, await _computer.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM duels WHERE profile_id = 1"));
        Assert.Equal(4, await _computer.Duels.CountDecidedAsync(other.Id, CancellationToken));
        var movies = await _computer.Movies.GetForProfileAsync(await _computer.GetProfileAsync(), CancellationToken);
        Assert.Equal(3, movies.Count);
        Assert.All(movies, movie => Assert.True(movie is { DuelCount: 0, WinCount: 0, EloRating: Movie.InitialEloRating }));
        Assert.Equal(3, Assert.Single(movies, movie => !movie.CanDuel).Id);
        await _computer.PlayAsync(1);

        var backup = Assert.Single(Directory.GetFiles(_computer.Database.BackupsDirectory, "*.cinelo"));
        await _computer.ImportAsync(new MemoryStream(await File.ReadAllBytesAsync(backup, CancellationToken)));

        Assert.Equal(figures, await _computer.Database.QueryStringsAsync(FiguresSql));
    }

    [Fact]
    public async Task ImportedProfileCanUndoItsLastDuel()
    {
        await _computer.AddLibraryAsync("A (2001) [tmdbid=1].mkv", "B (2002) [tmdbid=2].mkv");
        await _computer.PlayAsync(1);
        await _phone.ImportAsync(await _computer.ExportAsync(1));

        Assert.NotNull(await _phone.Duels.UndoLastAsync(1, CancellationToken));

        Assert.Equal(2, await _phone.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM profile_movies WHERE duel_count = 0 AND win_count = 0 AND elo_rating = 1500"));
    }

    [Fact]
    public async Task NewProfileTakesNameKindAndSource()
    {
        await _computer.Profiles.UpdateAsync(1, "Zoé", ProfileKind.Child, ProfileSource.Library, _computer.Time.GetUtcNow(), CancellationToken);

        var id = await _phone.ImportAsync(await _computer.ExportAsync(1));

        var profile = Assert.Single(await _phone.Profiles.GetAllAsync(CancellationToken), profile => profile.Id == id);
        Assert.Equal(("Zoé", ProfileKind.Child, ProfileSource.Library), (profile.Name, profile.Kind, profile.Source));
        Assert.Equal(2, (await _phone.Profiles.GetAllAsync(CancellationToken)).Count);
    }

    [Fact]
    public async Task ExportNeverContainsFileNames()
    {
        await _computer.AddLibraryAsync("Titanic (1997) [tmdbid=597] - copie privée.mkv", "B (2002) [tmdbid=2].mkv");
        await _computer.PlayAsync(1);

        var text = Encoding.UTF8.GetString((await _computer.ExportAsync(1)).ToArray());

        Assert.DoesNotContain(".mkv", text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bonjour")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"format":"cinelo-profile","version":2}""")]
    [InlineData("""{"format":"cinelo-profile","version":1,"name":"A","kind":"general","source":"catalog"}""")]
    [InlineData("""{"format":"cinelo-profile","version":1,"name":"A","kind":"autre","source":"catalog","movies":[],"duels":[]}""")]
    [InlineData("""{"format":"cinelo-profile","version":1,"name":"A","kind":"general","source":"catalog","movies":[null],"duels":[]}""")]
    [InlineData("""{"format":"cinelo-profile","version":1,"name":"A","kind":"general","source":"catalog","movies":[{"title":"X","duelCount":1,"winCount":2}],"duels":[]}""")]
    [InlineData("""{"format":"cinelo-profile","version":1,"name":"A","kind":"general","source":"catalog","movies":[{"title":"X"}],"duels":[{"left":0,"right":1}]}""")]
    [InlineData("""{"format":"cinelo-profile","version":1,"name":"A","kind":"general","source":"catalog","movies":[{"title":"X"},{"title":"Y"},{"title":"Z"}],"duels":[{"left":0,"right":1,"winner":2}]}""")]
    public async Task DamagedOrForeignFilesAreRefused(string content)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));

        await Assert.ThrowsAsync<ProfileFileException>(() => _phone.Exchange.ReadAsync(stream, CancellationToken));
    }

    [Fact]
    public async Task PhoneReceivesTheWholeFolder()
    {
        await _computer.AddLibraryAsync("Titanic (1997) [tmdbid=597].mkv", "Vacances (2011).mp4", "Film rare (1950) [tmdbid=999999].mkv");
        await _phone.UseCatalogAsync();
        var other = await _phone.Profiles.AddAsync("Autre", ProfileKind.General, ProfileSource.Catalog, _phone.Time.GetUtcNow(), CancellationToken);

        await _phone.ImportAsync(await _computer.ExportAsync(1), includeLibrary: true);

        var profile = await _phone.GetProfileAsync();
        Assert.Equal(ProfileSource.Library, profile.Source);
        var movies = await _phone.Movies.GetForProfileAsync(profile, CancellationToken);
        Assert.Equal(["Film rare", "Titanic", "Vacances"], movies.Select(movie => movie.Title).Order(StringComparer.Ordinal));
        Assert.All(movies, movie => Assert.True(movie.CanDuel));
        Assert.Equal("Titanic", Assert.Single(movies, movie => !ImportedMovieIds.IsImported(movie.CatalogId)).Title);
        Assert.Equal(302, (await _phone.Movies.GetForProfileAsync(other, CancellationToken)).Count(movie => movie.CanDuel));

        await new CatalogSynchronizer(_phone.Movies, _phone.Profiles, _phone.Time).SynchronizeAsync(CancellationToken);
        Assert.Equal(3, (await _phone.Movies.GetForProfileAsync(profile, CancellationToken)).Count(movie => movie.CanDuel));
    }

    [Fact]
    public async Task MovieRemovedFromTheFolderLeavesThePhoneAtTheNextImport()
    {
        await _computer.AddLibraryAsync("A (2001).mkv", "B (2002).mkv", "C (2003).mkv");
        await _phone.ImportAsync(await _computer.ExportAsync(1), includeLibrary: true);
        File.Delete(Path.Combine(_computer.Database.Directory, "Films", "B (2002).mkv"));
        await _computer.AddLibraryAsync("D (2004).mkv");

        await _phone.ImportAsync(await _computer.ExportAsync(1), includeLibrary: true);

        var movies = await _phone.Movies.GetForProfileAsync(await _phone.GetProfileAsync(), CancellationToken);
        Assert.Equal(["A", "C", "D"], movies.Where(movie => movie.CanDuel).Select(movie => movie.Title).Order(StringComparer.Ordinal));
        Assert.Equal(4, movies.Count);
    }

    [Fact]
    public async Task CatalogProfileLeavesTheFolderOfTheOtherProfilesAlone()
    {
        await _computer.AddLibraryAsync("A (2001).mkv", "B (2002).mkv");
        var file = await _computer.ExportAsync(1);
        await _phone.ImportAsync(file, includeLibrary: true);
        var catalog = await _computer.Profiles.AddAsync("Autre", ProfileKind.General, ProfileSource.Catalog, _computer.Time.GetUtcNow(), CancellationToken);

        var id = await _phone.ImportAsync(await _computer.ExportAsync(catalog.Id), includeLibrary: true);

        Assert.Equal(ProfileSource.Catalog, (await _phone.Profiles.GetAllAsync(CancellationToken)).Single(profile => profile.Id == id).Source);
        Assert.Equal(2, await _phone.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies WHERE is_present = 1"));
    }

    [Theory]
    [InlineData("Zoé", "Cinelo - Zoé.cinelo")]
    [InlineData(" a/b:c ", "Cinelo - a-b-c.cinelo")]
    public void FileNameIsSafe(string name, string expected) => Assert.Equal(expected, _phone.Exchange.GetFileName(name));

    private sealed class Device : IDisposable
    {
        public Device()
        {
            new DatabaseMigrator(Database.ConnectionFactory, Database.BackupsDirectory, TimeProvider.System).MigrateAsync().GetAwaiter().GetResult();
            Movies = new MovieRepository(Database.ConnectionFactory);
            Profiles = new ProfileRepository(Database.ConnectionFactory);
            Duels = new DuelRepository(Database.ConnectionFactory);
            Exchange = new ProfileExchange(Database.ConnectionFactory, Profiles, Movies, Database.BackupsDirectory, Time);
        }

        public TemporaryDatabase Database { get; } = new();

        public MutableTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 20, 21, 0, 0, TimeSpan.Zero));

        public MovieRepository Movies { get; }

        public ProfileRepository Profiles { get; }

        public DuelRepository Duels { get; }

        public ProfileExchange Exchange { get; }

        public void Dispose() => Database.Dispose();

        public async Task<Profile> GetProfileAsync() => (await Profiles.GetAllAsync(CancellationToken))[0];

        public async Task AddLibraryAsync(params string[] fileNames)
        {
            await Profiles.UpdateAsync(1, "Moi", ProfileKind.General, ProfileSource.Library, Time.GetUtcNow(), CancellationToken);
            var directory = Path.Combine(Database.Directory, "Films");
            Directory.CreateDirectory(directory);
            foreach (var fileName in fileNames)
            {
                await File.WriteAllTextAsync(Path.Combine(directory, fileName), string.Empty, CancellationToken);
            }

            await new LibrarySynchronizer(Movies, Time).SynchronizeAsync(directory, CancellationToken);
        }

        public async Task UseCatalogAsync()
        {
            await Profiles.UpdateAsync(1, "Moi", ProfileKind.General, ProfileSource.Catalog, Time.GetUtcNow(), CancellationToken);
            await new CatalogSynchronizer(Movies, Profiles, Time).SynchronizeAsync(CancellationToken);
        }

        public async Task PlayAsync(int count, Profile? profile = null)
        {
            var context = new ProfileContext();
            context.Set(profile ?? await GetProfileAsync());
            var service = new DuelService(Movies, Duels, new DuelPairSelector(new Random(1)), context, Time);
            for (var index = 0; index < count; index++)
            {
                var pair = await service.GetNextPairAsync(CancellationToken);
                await service.RecordAsync(pair!, index % 3 == 0 ? DuelOutcome.LeftWins : DuelOutcome.RightWins, CancellationToken);
            }
        }

        public async Task<MemoryStream> ExportAsync(long profileId)
        {
            var stream = new MemoryStream();
            await Exchange.ExportAsync(profileId, stream, CancellationToken);
            stream.Position = 0;
            return stream;
        }

        public async Task<long> ImportAsync(MemoryStream stream, bool includeLibrary = false)
        {
            stream.Position = 0;
            return await Exchange.ImportAsync(await Exchange.ReadAsync(stream, CancellationToken), includeLibrary, CancellationToken);
        }
    }
}

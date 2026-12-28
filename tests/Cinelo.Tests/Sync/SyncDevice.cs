using Cinelo.Core.Catalog;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Duels;
using Cinelo.Core.Library;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Core.Sync;
using Cinelo.Tests.Data;

namespace Cinelo.Tests.Sync;

internal sealed class SyncDevice : IDisposable
{
    private const string MovieName = "COALESCE(CASE WHEN {0}.catalog_id NOT LIKE 'import:%' THEN {0}.catalog_id END, {0}.title)";

    private readonly Random _random;

    public SyncDevice(int seed = 1)
    {
        _random = new Random(seed);
        new DatabaseMigrator(Database.ConnectionFactory, Database.BackupsDirectory, TimeProvider.System).MigrateAsync().GetAwaiter().GetResult();
        Movies = new MovieRepository(Database.ConnectionFactory);
        Profiles = new ProfileRepository(Database.ConnectionFactory);
        Duels = new DuelRepository(Database.ConnectionFactory);
        Store = new SyncStore(Database.ConnectionFactory, Time);
    }

    public TemporaryDatabase Database { get; } = new();

    public MutableTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 20, 21, 0, 0, TimeSpan.Zero));

    public MovieRepository Movies { get; }

    public ProfileRepository Profiles { get; }

    public DuelRepository Duels { get; }

    public SyncStore Store { get; }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public SyncService Service { get; private set; } = null!;

    public async Task ConnectAsync(ISyncServer server)
    {
        Service?.Dispose();
        Service = new SyncService(Store, server, Database.BackupsDirectory, Time) { RetryInterval = TimeSpan.FromSeconds(1) };
        await Service.InitializeAsync(Database.DatabasePath, CancellationToken);
    }

    public async Task SyncAsync()
    {
        await Service.PushAsync(CancellationToken);
        await Service.PullAsync(0, CancellationToken);
        await Service.PushAsync(CancellationToken);
    }

    public async Task<GroupJoin> RequestLinkAsync(SyncDevice host)
    {
        using var invitation = await host.Service.InviteAsync(CancellationToken);
        var waiting = host.Service.WaitForGuestAsync(invitation, CancellationToken);
        var result = await Service.RequestJoinAsync(invitation.DisplayCode, CancellationToken);
        Assert.True(await waiting);
        Assert.Equal(JoinOutcome.Ready, result.Outcome);
        return result.Group!;
    }

    public async Task LinkAsync(SyncDevice host, params (string Local, string Shared)[] choices)
    {
        var group = await RequestLinkAsync(host);
        await Service.JoinAsync(
            group,
            choices.ToDictionary(
                choice => group.ProfilesToPlace.Single(profile => profile.Name == choice.Local).Id,
                choice => group.AvailableProfiles.Single(profile => profile.Name == choice.Shared).SyncId),
            CancellationToken);
    }

    public void Dispose()
    {
        Service?.Dispose();
        Database.Dispose();
    }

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

    public Task UseCatalogAsync() => new CatalogSynchronizer(Movies, Profiles, Time).SynchronizeAsync(CancellationToken);

    public async Task<Profile> GetProfileAsync(string name) =>
        (await Profiles.GetAllAsync(CancellationToken)).Single(profile => profile.Name == name);

    public async Task PlayAsync(int count, string name = "Moi", params DuelOutcome[] outcomes)
    {
        var context = new ProfileContext();
        context.Set(await GetProfileAsync(name));
        var service = new DuelService(Movies, Duels, new DuelPairSelector(_random), context, Time);
        for (var index = 0; index < count; index++)
        {
            Time.Advance(TimeSpan.FromSeconds(5));
            var pair = await service.GetNextPairAsync(CancellationToken);
            var outcome = outcomes.Length > 0 ? outcomes[index % outcomes.Length] : _random.Next(2) == 0 ? DuelOutcome.LeftWins : DuelOutcome.RightWins;
            await service.RecordAsync(pair!, outcome, CancellationToken);
        }
    }

    public async Task<DuelRecord?> UndoAsync(string name = "Moi") =>
        await Duels.UndoLastAsync((await GetProfileAsync(name)).Id, CancellationToken);

    public async Task ResetAsync(string name = "Moi") =>
        await Profiles.ResetRankingAsync((await GetProfileAsync(name)).Id, Time.GetUtcNow(), CancellationToken);

    public async Task UndoResetAsync(string name = "Moi") =>
        await Profiles.UndoResetAsync((await GetProfileAsync(name)).Id, Time.GetUtcNow(), CancellationToken);

    public async Task<int> CountErasedDuelsAsync(string name = "Moi") =>
        (await Profiles.CountErasedDuelsAsync(Time.GetUtcNow(), CancellationToken)).GetValueOrDefault((await GetProfileAsync(name)).Id);

    public async Task ExcludeAsync(string catalogId, MovieExclusion? exclusion, string name = "Moi") =>
        await Movies.SetExclusionAsync(
            (await GetProfileAsync(name)).Id,
            await Database.ExecuteScalarAsync($"SELECT id FROM movies WHERE catalog_id = '{catalogId}'"),
            exclusion,
            Time.GetUtcNow(),
            CancellationToken);

    public async Task<string> GetSyncIdAsync(string name = "Moi") =>
        Assert.Single(await Database.QueryStringsAsync($"SELECT sync_id FROM profiles WHERE name = '{name}'"));

    public async Task JoinAsync(SyncDevice other, string name = "Moi") =>
        await Store.JoinProfileAsync((await GetProfileAsync(name)).Id, await other.GetSyncIdAsync(name), CancellationToken);

    public async Task<SyncMergeResult> ReceiveAsync(SyncDevice other)
    {
        var records = (await other.Store.ReadAllAsync(CancellationToken)).Select(record => SyncRecord.FromJson(record.ToJson())!).ToList();
        return await Store.MergeAsync(records, CancellationToken);
    }

    public Task<List<string>> ReadDuelsAsync() => Database.QueryStringsAsync($"""
        SELECT f.name || '|' || d.sync_id || '|' || d.position || '|' || {Name("l")} || '|' || {Name("r")} || '|' || COALESCE({Name("w")}, '')
            || '|' || d.left_elo_before || '|' || d.right_elo_before || '|' || d.left_elo_after || '|' || d.right_elo_after || '|' || d.created_at
        FROM duels d JOIN profiles f ON f.id = d.profile_id
        JOIN movies l ON l.id = d.left_movie_id JOIN movies r ON r.id = d.right_movie_id LEFT JOIN movies w ON w.id = d.winner_movie_id
        ORDER BY f.name, d.position, d.sync_id
        """);

    public Task<List<string>> ReadFiguresAsync() => Database.QueryStringsAsync($"""
        SELECT f.name || '|' || {Name("m")} || '|' || p.elo_rating || '|' || p.duel_count || '|' || p.win_count
            || '|' || COALESCE(p.exclusion_reason, '') || '|' || COALESCE(p.last_duel_at, '')
        FROM profile_movies p JOIN movies m ON m.id = p.movie_id JOIN profiles f ON f.id = p.profile_id
        WHERE p.duel_count > 0 OR p.exclusion_reason IS NOT NULL
        ORDER BY f.name, {Name("m")}
        """);

    public async Task AssertScoresFollowEveryDuelAsync()
    {
        var ratings = new Dictionary<(string Profile, string Movie), (double Elo, int Duels, int Wins)>();
        foreach (var line in await ReadDuelsAsync())
        {
            var cells = line.Split('|');
            var (leftKey, rightKey) = ((cells[0], cells[3]), (cells[0], cells[4]));
            var left = ratings.GetValueOrDefault(leftKey, (1500, 0, 0));
            var right = ratings.GetValueOrDefault(rightKey, (1500, 0, 0));
            var outcome = cells[5].Length == 0 ? DuelOutcome.Skipped : cells[5] == cells[3] ? DuelOutcome.LeftWins : DuelOutcome.RightWins;
            var (leftAfter, rightAfter) = EloCalculator.Compute(left.Elo, left.Duels, right.Elo, right.Duels, outcome);

            Assert.Equal([left.Elo, right.Elo, leftAfter, rightAfter], cells[6..10].Select(Parse), (expected, actual) => Math.Abs(expected - actual) < 1e-6);

            if (outcome != DuelOutcome.Skipped)
            {
                ratings[leftKey] = (leftAfter, left.Duels + 1, left.Wins + (outcome == DuelOutcome.LeftWins ? 1 : 0));
                ratings[rightKey] = (rightAfter, right.Duels + 1, right.Wins + (outcome == DuelOutcome.RightWins ? 1 : 0));
            }
        }

        var figures = (await ReadFiguresAsync()).Select(line => line.Split('|')).Where(cells => cells[3] != "0").ToList();
        Assert.Equal(ratings.Count, figures.Count);
        Assert.All(figures, cells =>
        {
            var (elo, duels, wins) = ratings[(cells[0], cells[1])];
            Assert.Equal(elo, Parse(cells[2]), 1e-6);
            Assert.Equal((duels, wins), ((int)Parse(cells[3]), (int)Parse(cells[4])));
        });
    }

    private static double Parse(string value) => double.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    public async Task<List<string>> ReadEverythingAsync() =>
    [
        .. await Database.QueryStringsAsync("SELECT sync_id || '|' || name || '|' || kind || '|' || source || '|' || reset_position FROM profiles ORDER BY sync_id"),
        .. await Database.QueryStringsAsync($"SELECT {Name("m")} || '|' || for_children FROM movies m WHERE for_children IS NOT NULL ORDER BY 1"),
        .. await ReadDuelsAsync(),
        .. await ReadFiguresAsync(),
    ];

    private static string Name(string alias) => MovieName.Replace("{0}", alias, StringComparison.Ordinal);
}

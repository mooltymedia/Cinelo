using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Core.Sync;

namespace Cinelo.Tests.Sync;

public sealed class SyncServiceTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Link_GivesANewDeviceTheWholeRanking()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(60);
        await computer.UndoAsync();
        await computer.ExcludeAsync("Q25188", MovieExclusion.NotSeen);

        await phone.LinkAsync(computer);

        Assert.True(computer.Service.IsLinked);
        Assert.True(phone.Service.IsLinked);
        Assert.Equal(59, (await phone.ReadDuelsAsync()).Count);
        Assert.Equal(await computer.ReadEverythingAsync(), await phone.ReadEverythingAsync());
        Assert.Equal(0, await computer.Store.CountPendingAsync(CancellationToken));
        Assert.Single(Directory.GetFiles(phone.Database.BackupsDirectory, $"*{SyncStore.BackupLabel}*"));
        Assert.Single(Directory.GetFiles(computer.Database.BackupsDirectory, $"*{SyncStore.BackupLabel}*"));

        await phone.SyncAsync();
        await computer.SyncAsync();
        Assert.Equal(await computer.ReadEverythingAsync(), await phone.ReadEverythingAsync());
    }

    [Fact]
    public async Task Link_CarriesALargeRankingQuickly()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.Database.ExecuteAsync(
            """
            WITH RECURSIVE n(i) AS (SELECT 0 UNION ALL SELECT i + 1 FROM n WHERE i < 5999)
            INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
            SELECT (SELECT id FROM profiles), 1 + i % 150, 151 + i % 150, NULL, 1500, 1500, 1500, 1500, strftime('%Y-%m-%dT%H:%M:%SZ', '2026-01-01', '+' || i || ' minutes') FROM n;
            """);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        await phone.LinkAsync(computer);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), $"{watch.Elapsed}");
        Assert.Equal(6000, (await phone.ReadDuelsAsync()).Count);

        await phone.PlayAsync(1);
        await SyncBothAsync(phone, computer);
        Assert.Equal(await computer.ReadEverythingAsync(), await phone.ReadEverythingAsync());
    }

    [Fact]
    public async Task Invite_SendsNothingUntilAnotherDeviceComes()
    {
        await using var server = await LocalServer.StartAsync(("InviteMinutes", "1"));
        using var computer = await CreateAsync(server, 1);
        await computer.PlayAsync(5);

        using var invitation = await computer.Service.InviteAsync(CancellationToken);
        var page = await server.CreateClient().PullAsync(
            invitation.GroupId, SyncCrypto.AccessToken(invitation.GroupKey), SyncCrypto.NewId(), 0, 0, CancellationToken);
        Assert.Empty(page.Payloads);
        Assert.False(computer.Service.IsLinked);

        computer.Time.Advance(TimeSpan.FromMinutes(2));
        Assert.False(await computer.Service.WaitForGuestAsync(invitation, CancellationToken));
        await computer.Service.AbandonAsync(invitation);

        Assert.False(computer.Service.IsLinked);
        Assert.Equal(0, await computer.Store.CountPendingAsync(CancellationToken));
        var refusal = await Assert.ThrowsAsync<SyncServerException>(() => server.CreateClient().PullAsync(
            invitation.GroupId, SyncCrypto.AccessToken(invitation.GroupKey), SyncCrypto.NewId(), 0, 0, CancellationToken));
        Assert.Equal(SyncFailure.Refused, refusal.Failure);
    }

    [Fact]
    public async Task EveryChange_TravelsBothWays()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(10);
        await phone.LinkAsync(computer);
        var changes = new List<IReadOnlyList<long>>();
        computer.Service.RemoteChangesApplied += (_, change) => changes.Add(change.ProfileIds);

        await phone.PlayAsync(12);
        await phone.UndoAsync();
        await phone.ExcludeAsync("Q25188", MovieExclusion.NotInterested);
        await phone.Movies.SetForChildrenAsync(
            await phone.Database.ExecuteScalarAsync("SELECT id FROM movies WHERE catalog_id = 'Q44578'"), true, phone.Time.GetUtcNow(), CancellationToken);
        await phone.Profiles.AddAsync("Invité", ProfileKind.Child, ProfileSource.Catalog, phone.Time.GetUtcNow(), CancellationToken);
        await phone.PlayAsync(4, "Invité");
        await SyncBothAsync(phone, computer);

        Assert.Equal(25, (await computer.ReadDuelsAsync()).Count);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
        Assert.Contains((await computer.GetProfileAsync("Invité")).Id, changes.SelectMany(ids => ids));

        await computer.ResetAsync();
        await computer.PlayAsync(3);
        var guest = await computer.GetProfileAsync("Invité");
        await computer.Profiles.UpdateAsync(guest.Id, "Petit", ProfileKind.Child, ProfileSource.Catalog, computer.Time.GetUtcNow().AddMinutes(5), CancellationToken);
        await computer.ExcludeAsync("Q25188", null);
        await SyncBothAsync(computer, phone);

        Assert.Equal(7, (await phone.ReadDuelsAsync()).Count);
        Assert.Equal(await computer.ReadEverythingAsync(), await phone.ReadEverythingAsync());
        await phone.AssertScoresFollowEveryDuelAsync();

        await phone.Profiles.DeleteAsync((await phone.GetProfileAsync("Petit")).Id, CancellationToken);
        await SyncBothAsync(phone, computer);

        Assert.Equal(["Moi"], (await computer.Profiles.GetAllAsync(CancellationToken)).Select(profile => profile.Name));
        changes.Clear();
        await SyncBothAsync(phone, computer);
        Assert.Empty(changes);
        Assert.Equal(0, await computer.Store.CountPendingAsync(CancellationToken));
        Assert.Equal(0, await phone.Store.CountPendingAsync(CancellationToken));
    }

    [Fact]
    public async Task Link_AsksWhereToPutARankingAndAddsItToTheChosenProfile()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(20);
        await phone.PlayAsync(15);

        var group = await phone.RequestLinkAsync(computer);

        Assert.False(phone.Service.IsLinked);
        Assert.Equal(("Moi", 15), group.ProfilesToPlace.Select(profile => (profile.Name, profile.DuelCount)).Single());
        Assert.Equal(("Moi", 20), group.AvailableProfiles.Select(profile => (profile.Name, profile.DuelCount)).Single());

        await phone.Service.JoinAsync(
            group, new Dictionary<long, string> { [group.ProfilesToPlace[0].Id] = group.AvailableProfiles[0].SyncId }, CancellationToken);
        await SyncBothAsync(phone, computer);

        Assert.Equal(35, (await computer.ReadDuelsAsync()).Count);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
        await computer.AssertScoresFollowEveryDuelAsync();
    }

    [Fact]
    public async Task Link_CanKeepARankingApart()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(20);
        await phone.PlayAsync(15);

        await phone.LinkAsync(computer);
        await SyncBothAsync(phone, computer);
        await SyncBothAsync(phone, computer);

        Assert.Equal([15, 20], (await computer.Profiles.GetAllAsync(CancellationToken)).Select(profile => profile.DuelCount).Order());
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
    }

    [Fact]
    public async Task Offline_KeepsPlayingAndSendsLater()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(5);
        await phone.LinkAsync(computer);

        await server.StopAsync();
        await phone.PlayAsync(6);
        await computer.PlayAsync(7);
        var failure = await Assert.ThrowsAsync<SyncServerException>(() => phone.Service.PushAsync(CancellationToken));
        Assert.Equal(SyncFailure.Offline, failure.Failure);
        Assert.True(await phone.Store.CountPendingAsync(CancellationToken) >= 6);

        await server.RestartAsync();
        await SyncBothAsync(phone, computer);

        Assert.Equal(18, (await computer.ReadDuelsAsync()).Count);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
        await computer.AssertScoresFollowEveryDuelAsync();
    }

    [Fact]
    public async Task Run_SyncsInTheBackgroundAndTellsTheStatus()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(5);
        await phone.LinkAsync(computer);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        var loops = Task.WhenAll(computer.Service.RunAsync(stop.Token), phone.Service.RunAsync(stop.Token));

        await phone.PlayAsync(3);
        await WaitAsync(async () => (await computer.ReadDuelsAsync()).Count == 8, computer, phone);
        await WaitAsync(() => Task.FromResult(computer.Service.Status == SyncStatus.UpToDate), computer, phone);

        await server.StopAsync();
        await computer.PlayAsync(2);
        await WaitAsync(() => Task.FromResult(computer.Service.Status == SyncStatus.Waiting), computer, phone);

        await server.RestartAsync();
        await WaitAsync(async () => (await phone.ReadDuelsAsync()).Count == 10, computer, phone);
        await WaitAsync(() => Task.FromResult(computer.Service.Status == SyncStatus.UpToDate), computer, phone);

        await stop.CancelAsync();
        await loops.WaitAsync(TimeSpan.FromSeconds(15), CancellationToken);
    }

    [Fact]
    public async Task Run_WhenTheServerIsFull_SaysSo()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await phone.LinkAsync(computer);
        await server.StopAsync();
        await server.RestartAsync(("MaxGroupBytes", "10"));
        await phone.PlayAsync(1);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        var loop = phone.Service.RunAsync(stop.Token);

        await WaitAsync(() => Task.FromResult(phone.Service.Status == SyncStatus.Full), phone);

        Assert.True(await phone.Store.CountPendingAsync(CancellationToken) > 0);
        await stop.CancelAsync();
        await loop.WaitAsync(TimeSpan.FromSeconds(15), CancellationToken);
    }

    [Fact]
    public async Task Repair_RebuildsTheGroupWhenTheServerLostEverything()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        using var tablet = await CreateAsync(server, 3);
        await computer.PlayAsync(10);
        await phone.LinkAsync(computer);
        await SyncBothAsync(phone, computer);
        Assert.False(await computer.Service.RepairAsync(CancellationToken));

        await phone.PlayAsync(3);
        await phone.Service.PushAsync(CancellationToken);
        await server.LoseDataAsync();
        await computer.PlayAsync(2);

        Assert.True(await computer.Service.RepairAsync(CancellationToken));
        await computer.SyncAsync();
        Assert.True(await phone.Service.RepairAsync(CancellationToken));
        await SyncBothAsync(phone, computer);

        Assert.Equal(15, (await computer.ReadDuelsAsync()).Count);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
        Assert.False(await computer.Service.RepairAsync(CancellationToken));
        Assert.False(await phone.Service.RepairAsync(CancellationToken));

        await tablet.LinkAsync(phone);
        Assert.Equal(await phone.ReadEverythingAsync(), await tablet.ReadEverythingAsync());
    }

    [Fact]
    public async Task Repair_NoticesAnOldServerBackup()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(4);
        await phone.LinkAsync(computer);
        await SyncBothAsync(phone, computer);
        var backup = await server.SaveDataAsync();

        await phone.PlayAsync(1);
        await phone.SyncAsync();
        await server.RestoreDataAsync(backup);
        await computer.PlayAsync(5);
        await computer.SyncAsync();

        Assert.True(await phone.Service.RepairAsync(CancellationToken));
        await SyncBothAsync(phone, computer);

        Assert.Equal(10, (await computer.ReadDuelsAsync()).Count);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
    }

    [Fact]
    public async Task RequestJoin_WithAWrongCodeOrNoServer_ChangesNothing()
    {
        await using var server = await LocalServer.StartAsync();
        using var phone = await CreateAsync(server, 1);
        await phone.PlayAsync(3);
        var before = await phone.ReadEverythingAsync();

        Assert.Equal(JoinOutcome.UnknownCode, (await phone.Service.RequestJoinAsync("AAAA-AAAA", CancellationToken)).Outcome);
        Assert.Equal(JoinOutcome.UnknownCode, (await phone.Service.RequestJoinAsync("pas un code", CancellationToken)).Outcome);
        await server.StopAsync();
        Assert.Equal(JoinOutcome.Offline, (await phone.Service.RequestJoinAsync("AAAA-AAAA", CancellationToken)).Outcome);

        Assert.False(phone.Service.IsLinked);
        Assert.Equal(before, await phone.ReadEverythingAsync());
    }

    [Fact]
    public async Task LeavingThenComingBack_NeitherResetsNorDeletesForTheOthers()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(10);
        await computer.Profiles.AddAsync("Autre", ProfileKind.General, ProfileSource.Catalog, computer.Time.GetUtcNow(), CancellationToken);
        await computer.PlayAsync(6, "Autre");
        await phone.LinkAsync(computer);

        await phone.Service.LeaveAsync(CancellationToken);
        Assert.False(phone.Service.IsLinked);
        await phone.Profiles.DeleteAsync((await phone.GetProfileAsync("Autre")).Id, CancellationToken);
        await phone.ResetAsync();
        await phone.PlayAsync(2);
        await SyncBothAsync(phone, computer);
        Assert.Equal(16, (await computer.ReadDuelsAsync()).Count);

        var group = await phone.RequestLinkAsync(computer);
        Assert.Empty(group.ProfilesToPlace);
        await phone.Service.JoinAsync(group, new Dictionary<long, string>(), CancellationToken);
        await SyncBothAsync(phone, computer);

        Assert.Equal(18, (await computer.ReadDuelsAsync()).Count);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
        await computer.AssertScoresFollowEveryDuelAsync();
    }

    [Fact]
    public async Task ComingBackWithAProfileDeletedMeanwhile_KeepsItUnderANewIdentity()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(2);
        await computer.Profiles.AddAsync("Autre", ProfileKind.General, ProfileSource.Catalog, computer.Time.GetUtcNow(), CancellationToken);
        await computer.PlayAsync(6, "Autre");
        await phone.LinkAsync(computer);
        await phone.Service.LeaveAsync(CancellationToken);
        await computer.Profiles.DeleteAsync((await computer.GetProfileAsync("Autre")).Id, CancellationToken);
        await computer.SyncAsync();

        var group = await phone.RequestLinkAsync(computer);
        Assert.Equal("Autre", Assert.Single(group.ProfilesToPlace).Name);
        await phone.Service.JoinAsync(group, new Dictionary<long, string>(), CancellationToken);
        await SyncBothAsync(phone, computer);

        Assert.Equal(6, (await computer.GetProfileAsync("Autre")).DuelCount);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
    }

    [Fact]
    public async Task ComingBackWithAProfileDeletedMeanwhile_CanAddItsDuelsToAnother()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(2);
        await computer.Profiles.AddAsync("Autre", ProfileKind.General, ProfileSource.Catalog, computer.Time.GetUtcNow(), CancellationToken);
        await computer.PlayAsync(6, "Autre");
        await phone.LinkAsync(computer);
        await phone.Service.LeaveAsync(CancellationToken);
        await computer.Profiles.DeleteAsync((await computer.GetProfileAsync("Autre")).Id, CancellationToken);
        await computer.Profiles.AddAsync("Nouveau", ProfileKind.General, ProfileSource.Catalog, computer.Time.GetUtcNow(), CancellationToken);
        await computer.PlayAsync(3, "Nouveau");
        await computer.SyncAsync();

        await phone.LinkAsync(computer, ("Autre", "Nouveau"));
        await SyncBothAsync(phone, computer);

        Assert.Equal(9, (await computer.GetProfileAsync("Nouveau")).DuelCount);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
        await computer.AssertScoresFollowEveryDuelAsync();
    }

    [Fact]
    public async Task Erase_ClosesTheGroupForEveryoneAndKeepsLocalData()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(4);
        await phone.LinkAsync(computer);
        await SyncBothAsync(phone, computer);

        await computer.Service.EraseAsync(CancellationToken);
        Assert.False(await phone.Service.RepairAsync(CancellationToken));

        Assert.False(computer.Service.IsLinked);
        Assert.False(phone.Service.IsLinked);
        Assert.Equal(4, (await computer.ReadDuelsAsync()).Count);
        Assert.Equal(4, (await phone.ReadDuelsAsync()).Count);

        await computer.LinkAsync(phone);
        Assert.Equal(4, (await computer.ReadDuelsAsync()).Count);
    }

    [Fact]
    public async Task ACopyOfTheDatabase_BecomesADeviceOfItsOwn()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await phone.LinkAsync(computer);
        var device = (await computer.Store.GetStateAsync(CancellationToken)).DeviceId;

        await computer.Service.InitializeAsync(computer.Database.DatabasePath, CancellationToken);
        Assert.Equal(device, (await computer.Store.GetStateAsync(CancellationToken)).DeviceId);

        await computer.Service.InitializeAsync("ailleurs", CancellationToken);
        Assert.NotEqual(device, (await computer.Store.GetStateAsync(CancellationToken)).DeviceId);
        await phone.PlayAsync(2);
        await SyncBothAsync(phone, computer);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    public async Task ThreeDevicesPlayingAnyhow_EndWithTheSameRanking(int seed)
    {
        await using var server = await LocalServer.StartAsync(("PageSize", "40"));
        using var first = await CreateAsync(server, seed);
        using var second = await CreateAsync(server, seed + 100);
        using var third = await CreateAsync(server, seed + 200);
        var random = new Random(seed);
        await first.PlayAsync(20);
        await second.PlayAsync(8);
        await second.LinkAsync(first, ("Moi", "Moi"));
        await third.LinkAsync(second);
        SyncDevice[] devices = [first, second, third];

        for (var step = 0; step < 40; step++)
        {
            var device = devices[random.Next(3)];
            device.Time.Advance(TimeSpan.FromSeconds(random.Next(200)));
            switch (random.Next(8))
            {
                case 0:
                    await device.UndoAsync();
                    break;
                case 1:
                    await device.ExcludeAsync("Q25188", random.Next(2) == 0 ? MovieExclusion.NotSeen : null);
                    break;
                case 2 when random.Next(4) == 0:
                    await device.ResetAsync();
                    break;
                case 3 or 4 or 5:
                    await device.SyncAsync();
                    break;
                default:
                    await device.PlayAsync(random.Next(1, 5));
                    break;
            }
        }

        for (var round = 0; round < 3; round++)
        {
            foreach (var device in devices)
            {
                await PullEverythingAsync(device);
            }
        }

        Assert.Equal(await first.ReadEverythingAsync(), await second.ReadEverythingAsync());
        Assert.Equal(await first.ReadEverythingAsync(), await third.ReadEverythingAsync());
        await third.AssertScoresFollowEveryDuelAsync();
    }

    private static async Task<SyncDevice> CreateAsync(LocalServer server, int seed)
    {
        var device = new SyncDevice(seed);
        await device.UseCatalogAsync();
        await device.ConnectAsync(server.CreateClient());
        return device;
    }

    private static async Task SyncBothAsync(SyncDevice sender, SyncDevice receiver)
    {
        await PullEverythingAsync(sender);
        await PullEverythingAsync(receiver);
        await PullEverythingAsync(sender);
        await PullEverythingAsync(receiver);
    }

    private static async Task PullEverythingAsync(SyncDevice device)
    {
        long cursor;
        do
        {
            cursor = (await device.Store.GetStateAsync(CancellationToken)).Cursor;
            await device.SyncAsync();
        }
        while ((await device.Store.GetStateAsync(CancellationToken)).Cursor != cursor);
    }

    private static async Task WaitAsync(Func<Task<bool>> condition, params SyncDevice[] devices)
    {
        for (var attempt = 0; attempt < 300; attempt++)
        {
            if (await condition())
            {
                return;
            }

            foreach (var device in devices)
            {
                device.Time.Advance(TimeSpan.FromSeconds(1));
            }

            await Task.Delay(50, CancellationToken);
        }

        Assert.Fail("The expected state never came.");
    }
}

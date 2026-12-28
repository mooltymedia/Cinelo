using System.Text;
using Cinelo.Core.Duels;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Core.Sync;

namespace Cinelo.Tests.Sync;

public sealed class SyncStoreTests : IDisposable
{
    private const string Titanic = "Q44578";

    private readonly SyncDevice _computer = new(1);
    private readonly SyncDevice _phone = new(2);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _computer.Dispose();
        _phone.Dispose();
    }

    [Fact]
    public async Task LinkingAnEmptyPhoneGivesTheSameRankingAndChangesNothingOnTheComputer()
    {
        await LinkAsync(80);
        var before = await _computer.ReadEverythingAsync();

        await _phone.ReceiveAsync(_computer);
        Assert.Equal(before, await _phone.ReadEverythingAsync());

        var result = await _computer.ReceiveAsync(_phone);

        Assert.Equal(before, await _computer.ReadEverythingAsync());
        Assert.Empty(result.ChangedProfileIds);
        Assert.Empty(result.ToSend);
        Assert.Empty(result.Deferred);
    }

    [Fact]
    public async Task ReceivingTheSameDuelsTwiceCountsThemOnce()
    {
        await LinkAsync(20);

        await _phone.ReceiveAsync(_computer);
        var result = await _phone.ReceiveAsync(_computer);

        Assert.Equal(20, await _phone.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.Empty(result.ChangedProfileIds);
    }

    [Fact]
    public async Task LateDuelTakesItsPlaceAndOnlyLaterScoresChange()
    {
        string[] files = ["A (2001).mkv", "B (2002).mkv", "C (2003).mkv", "D (2004).mkv"];
        await _computer.AddLibraryAsync(files);
        await _phone.AddLibraryAsync(files);
        await _phone.JoinAsync(_computer);
        await _computer.PlayAsync(30);
        await _phone.ReceiveAsync(_computer);
        _phone.Time.Advance(_computer.Time.GetUtcNow() - _phone.Time.GetUtcNow());
        await _phone.PlayAsync(5);
        _computer.Time.Advance(TimeSpan.FromHours(1));
        await _computer.PlayAsync(30);
        var before = await _computer.ReadDuelsAsync();

        await _computer.ReceiveAsync(_phone);
        await _phone.ReceiveAsync(_computer);

        var after = await _computer.ReadDuelsAsync();
        Assert.Equal(65, after.Count);
        Assert.Equal(before.Take(30), after.Take(30));
        Assert.NotEqual(before.TakeLast(30), after.TakeLast(30));
        await _computer.AssertScoresFollowEveryDuelAsync();
        Assert.Equal(await _phone.ReadEverythingAsync(), await _computer.ReadEverythingAsync());
    }

    [Fact]
    public async Task CancelledVoteDisappearsEverywhereAndNeverComesBack()
    {
        await LinkAsync(10);
        await _phone.ReceiveAsync(_computer);
        await _phone.PlayAsync(3);
        await _computer.UndoAsync();

        await _phone.ReceiveAsync(_computer);
        await _computer.ReceiveAsync(_phone);
        await _computer.ReceiveAsync(_phone);

        Assert.Equal(12, await _computer.Duels.CountDecidedAsync(1, CancellationToken));
        await _computer.AssertScoresFollowEveryDuelAsync();
        Assert.Equal(await _phone.ReadEverythingAsync(), await _computer.ReadEverythingAsync());
    }

    [Fact]
    public async Task DuelReceivedAfterItsCancellationIsRefusedAndTheCancellationIsSentAgain()
    {
        await LinkAsync(10);
        var old = await _computer.Store.ReadAllAsync(CancellationToken);
        await _computer.UndoAsync();
        await _phone.ReceiveAsync(_computer);

        var result = await _phone.Store.MergeAsync(old, CancellationToken);

        Assert.Equal(9, await _phone.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.True(Assert.Single(result.ToSend) is { Entity: SyncRecord.Duel, IsDeleted: true });
    }

    [Fact]
    public async Task ResetErasesEarlierDuelsOfTheOtherDeviceAndKeepsLaterOnes()
    {
        await LinkAsync(10);
        await _phone.ReceiveAsync(_computer);
        await _phone.ExcludeAsync(Titanic, MovieExclusion.NotSeen);
        await _phone.PlayAsync(4);
        _computer.Time.Advance(TimeSpan.FromHours(1));
        await _computer.ResetAsync();
        _phone.Time.Advance(TimeSpan.FromHours(2));
        await _phone.PlayAsync(3);

        await _computer.ReceiveAsync(_phone);
        await _phone.ReceiveAsync(_computer);

        Assert.Equal(3, await _computer.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.Contains(await _computer.ReadFiguresAsync(), line => line.Contains("not_seen", StringComparison.Ordinal));
        Assert.Equal(await _phone.ReadEverythingAsync(), await _computer.ReadEverythingAsync());
    }

    [Fact]
    public async Task DuelPlayedJustAfterAResetIsKeptEvenWithALateClock()
    {
        await LinkAsync(10);
        await _computer.ResetAsync();
        _computer.Time.Advance(TimeSpan.FromDays(-2));
        await _computer.PlayAsync(2);

        await _phone.ReceiveAsync(_computer);

        Assert.Equal(2, await _phone.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.Equal(await _computer.ReadEverythingAsync(), await _phone.ReadEverythingAsync());
    }

    [Fact]
    public async Task LastExclusionWins()
    {
        await LinkAsync(0);
        await _computer.ExcludeAsync(Titanic, MovieExclusion.NotSeen);
        await _phone.ReceiveAsync(_computer);
        await _phone.ExcludeAsync(Titanic, null);

        await _computer.ReceiveAsync(_phone);
        await _phone.ReceiveAsync(_computer);

        Assert.Empty(await _computer.ReadFiguresAsync());
        Assert.Empty(await _phone.ReadFiguresAsync());
    }

    [Fact]
    public async Task ExclusionRemovedBeforeAResetStaysRemoved()
    {
        await LinkAsync(0);
        await _computer.ExcludeAsync(Titanic, MovieExclusion.NotSeen);
        await _phone.ReceiveAsync(_computer);
        await _phone.ExcludeAsync(Titanic, null);
        await _phone.ResetAsync();

        await _phone.ReceiveAsync(_computer);
        await _computer.ReceiveAsync(_phone);

        Assert.Empty(await _computer.ReadFiguresAsync());
        Assert.Empty(await _phone.ReadFiguresAsync());
    }

    [Fact]
    public async Task ChildrenChoiceFollows()
    {
        await LinkAsync(0);
        var id = await _computer.Database.ExecuteScalarAsync($"SELECT id FROM movies WHERE catalog_id = '{Titanic}'");
        await _computer.Movies.SetForChildrenAsync(id, true, _computer.Time.GetUtcNow(), CancellationToken);
        await _phone.ReceiveAsync(_computer);
        Assert.Equal(1, await _phone.Database.ExecuteScalarAsync($"SELECT for_children FROM movies WHERE catalog_id = '{Titanic}'"));

        await _phone.Movies.SetForChildrenAsync(
            await _phone.Database.ExecuteScalarAsync($"SELECT id FROM movies WHERE catalog_id = '{Titanic}'"), null, _phone.Time.GetUtcNow(), CancellationToken);
        await _computer.ReceiveAsync(_phone);
        await _phone.ReceiveAsync(_computer);

        Assert.Equal(await _phone.ReadEverythingAsync(), await _computer.ReadEverythingAsync());
        Assert.Equal(1, await _computer.Database.ExecuteScalarAsync($"SELECT for_children IS NULL FROM movies WHERE catalog_id = '{Titanic}'"));
    }

    [Fact]
    public async Task ProfilesWithTheSameNameStaySeparate()
    {
        await _computer.UseCatalogAsync();
        await _phone.UseCatalogAsync();
        await _computer.PlayAsync(6);
        await _phone.PlayAsync(4);

        await _phone.ReceiveAsync(_computer);
        await _computer.ReceiveAsync(_phone);
        await _phone.ReceiveAsync(_computer);

        Assert.Equal(["Moi", "Moi (2)"], (await _computer.Profiles.GetAllAsync(CancellationToken)).Select(profile => profile.Name).Order(StringComparer.Ordinal));
        Assert.Equal([4, 6], (await _computer.Profiles.GetAllAsync(CancellationToken)).Select(profile => profile.DuelCount).Order());
        Assert.Equal(await _phone.ReadEverythingAsync(), await _computer.ReadEverythingAsync());
    }

    [Fact]
    public async Task ProfilesCanSwapNames()
    {
        await LinkAsync(0);
        var other = await _computer.Profiles.AddAsync("Zoé", ProfileKind.Child, ProfileSource.Catalog, _computer.Time.GetUtcNow(), CancellationToken);
        await _phone.ReceiveAsync(_computer);
        _computer.Time.Advance(TimeSpan.FromMinutes(1));
        await _computer.Profiles.UpdateAsync(1, "Tmp", ProfileKind.General, ProfileSource.Catalog, _computer.Time.GetUtcNow(), CancellationToken);
        await _computer.Profiles.UpdateAsync(other.Id, "Moi", ProfileKind.Child, ProfileSource.Catalog, _computer.Time.GetUtcNow(), CancellationToken);
        await _computer.Profiles.UpdateAsync(1, "Zoé", ProfileKind.General, ProfileSource.Catalog, _computer.Time.GetUtcNow(), CancellationToken);

        await _phone.ReceiveAsync(_computer);

        Assert.Equal(await _computer.ReadEverythingAsync(), await _phone.ReadEverythingAsync());
    }

    [Fact]
    public async Task DeletedProfileDisappearsEverywhereAndNeverComesBack()
    {
        await LinkAsync(0);
        var other = await _computer.Profiles.AddAsync("Zoé", ProfileKind.Child, ProfileSource.Catalog, _computer.Time.GetUtcNow(), CancellationToken);
        await _computer.PlayAsync(3, "Zoé");
        await _phone.ReceiveAsync(_computer);
        await _phone.PlayAsync(2, "Zoé");
        await _computer.Profiles.DeleteAsync(other.Id, CancellationToken);

        var result = await _computer.ReceiveAsync(_phone);
        await _phone.ReceiveAsync(_computer);

        Assert.True(Assert.Single(result.ToSend) is { Entity: SyncRecord.Profile, IsDeleted: true });
        Assert.Equal("Moi", Assert.Single(await _computer.Profiles.GetAllAsync(CancellationToken)).Name);
        Assert.Equal("Moi", Assert.Single(await _phone.Profiles.GetAllAsync(CancellationToken)).Name);
    }

    [Fact]
    public async Task AProfileAlwaysRemains()
    {
        await LinkAsync(3);
        await _phone.ReceiveAsync(_computer);
        await _computer.Profiles.AddAsync("Zoé", ProfileKind.General, ProfileSource.Catalog, _computer.Time.GetUtcNow(), CancellationToken);
        await _computer.Profiles.DeleteAsync(1, CancellationToken);
        var deletion = (await _computer.Store.ReadAllAsync(CancellationToken)).Where(record => record.IsDeleted == true).ToList();

        await _phone.Store.MergeAsync(deletion, CancellationToken);

        Assert.Equal(0, Assert.Single(await _phone.Profiles.GetAllAsync(CancellationToken)).DuelCount);
    }

    [Fact]
    public async Task JoiningAProfileAddsThePhoneDuelsToIt()
    {
        await _computer.UseCatalogAsync();
        await _phone.UseCatalogAsync();
        await _computer.PlayAsync(6);
        await _phone.PlayAsync(2);
        await _phone.ResetAsync();
        await _phone.PlayAsync(4);

        await _phone.JoinAsync(_computer);
        await _phone.ReceiveAsync(_computer);
        await _computer.ReceiveAsync(_phone);

        Assert.Equal(10, Assert.Single(await _computer.Profiles.GetAllAsync(CancellationToken)).DuelCount);
        await _computer.AssertScoresFollowEveryDuelAsync();
        Assert.Equal(await _phone.ReadEverythingAsync(), await _computer.ReadEverythingAsync());
    }

    [Fact]
    public async Task DuelsAlreadyCopiedOnThePhoneAreNotCountedTwice()
    {
        await _computer.UseCatalogAsync();
        await _phone.UseCatalogAsync();
        await _computer.PlayAsync(40);
        var before = await _computer.ReadFiguresAsync();
        await _phone.ReceiveAsync(_computer);
        await _phone.Database.ExecuteAsync("""
            DELETE FROM profiles WHERE id = 1;
            UPDATE duels SET sync_id = lower(hex(randomblob(16)));
            UPDATE profiles SET sync_id = lower(hex(randomblob(16))), name = 'Moi';
            """);

        await _phone.JoinAsync(_computer);
        await _phone.ReceiveAsync(_computer);
        await _computer.ReceiveAsync(_phone);
        await _phone.ReceiveAsync(_computer);

        Assert.Equal(before, await _computer.ReadFiguresAsync());
        Assert.Equal(before, await _phone.ReadFiguresAsync());
        Assert.Equal(40, (await _phone.GetProfileAsync("Moi")).DuelCount);
    }

    [Fact]
    public async Task UnknownFolderMoviesAreCreatedAndRecognisedAfterwards()
    {
        await _computer.AddLibraryAsync("Titanic (1997) [tmdbid=597].mkv", "Vacances (2011).mp4", "Film rare (1950) [tmdbid=999999].mkv");
        await _phone.UseCatalogAsync();
        await _phone.JoinAsync(_computer);
        await _computer.PlayAsync(6);
        await _phone.ReceiveAsync(_computer);
        await _computer.Database.ExecuteAsync("UPDATE movies SET title = 'Nos vacances', tmdb_id = 888888 WHERE title = 'Vacances'");
        await _computer.PlayAsync(6);

        await _phone.ReceiveAsync(_computer);
        await _computer.ReceiveAsync(_phone);

        Assert.Equal(12, await _phone.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.Equal(304, await _phone.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies"));
        Assert.Equal(0, await _phone.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies WHERE catalog_id LIKE 'import:%' AND is_in_catalog = 1"));
        Assert.Equal(1, await _phone.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies WHERE title = 'Nos vacances' AND is_present = 1"));
        Assert.Equal(3, await _computer.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM movies"));
    }

    [Fact]
    public async Task RecordsNeverContainFileNamesOrPaths()
    {
        await _computer.AddLibraryAsync("Titanic (1997) [tmdbid=597] - copie privée.mkv", "B (2002) [tmdbid=2].mkv");
        await _computer.PlayAsync(2);

        var records = await _computer.Store.ReadAllAsync(CancellationToken);

        Assert.NotEmpty(records);
        Assert.All(records, record => Assert.DoesNotContain(".mkv", Encoding.UTF8.GetString(record.ToJson()), StringComparison.OrdinalIgnoreCase));
        Assert.All(records, record => Assert.True(record.IsValid));
        Assert.All(records, record => Assert.Equal(record, SyncRecord.FromJson(record.ToJson())));
    }

    [Fact]
    public async Task RecordsReceivedTooEarlyAreHandedBackAndDamagedOnesIgnored()
    {
        await LinkAsync(1);
        var records = await _computer.Store.ReadAllAsync(CancellationToken);
        var duel = records.Single(record => record.Entity == SyncRecord.Duel);

        var early = await _phone.Store.MergeAsync(
            [duel, duel with { RightMovieId = duel.LeftMovieId }, duel with { Position = null }, new SyncRecord { Entity = "future", Id = "1" }],
            CancellationToken);
        Assert.Equal(2, early.Deferred.Count);
        Assert.Empty(early.ChangedProfileIds);

        await _phone.Store.MergeAsync([.. records.Where(record => record != duel), .. early.Deferred], CancellationToken);

        Assert.Equal(1, await _phone.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.Null(SyncRecord.FromJson("{\"id\":"u8));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task DevicesPlayingInAnyOrderAlwaysEndUpIdentical(int seed)
    {
        using var tablet = new SyncDevice(seed + 100);
        SyncDevice[] devices = [_computer, _phone, tablet];
        var random = new Random(seed);
        foreach (var device in devices)
        {
            await device.UseCatalogAsync();
            device.Time.Advance(TimeSpan.FromSeconds(random.Next(-600, 600)));
        }

        await _phone.JoinAsync(_computer);
        await tablet.JoinAsync(_computer);
        await _computer.Profiles.AddAsync("Zoé", ProfileKind.Child, ProfileSource.Catalog, _computer.Time.GetUtcNow(), CancellationToken);
        await _phone.ReceiveAsync(_computer);
        await tablet.ReceiveAsync(_computer);

        for (var step = 0; step < 60; step++)
        {
            var device = devices[random.Next(3)];
            device.Time.Advance(TimeSpan.FromSeconds(random.Next(120)));
            var profiles = await device.Profiles.GetAllAsync(CancellationToken);
            var name = profiles[random.Next(profiles.Count)].Name;
            switch (random.Next(12))
            {
                case <= 4:
                    await device.PlayAsync(random.Next(1, 6), name);
                    break;
                case 5:
                    await device.PlayAsync(1, name, DuelOutcome.Skipped);
                    break;
                case 6 or 7:
                    await device.UndoAsync(name);
                    break;
                case 8:
                    await device.ExcludeAsync(Titanic, random.Next(3) switch { 0 => null, 1 => MovieExclusion.NotSeen, _ => MovieExclusion.NotInterested }, name);
                    break;
                case 9 when random.Next(3) == 0:
                    await device.ResetAsync(name);
                    break;
                case 9:
                    var current = await device.GetProfileAsync(name);
                    await device.Profiles.UpdateAsync(current.Id, $"Nom {random.Next(3)} {current.Id}", current.Kind, current.Source, device.Time.GetUtcNow(), CancellationToken);
                    break;
                default:
                    await device.ReceiveAsync(devices[random.Next(3)]);
                    break;
            }
        }

        for (var round = 0; round < 3; round++)
        {
            foreach (var device in devices)
            {
                foreach (var other in devices.Where(other => other != device))
                {
                    await device.ReceiveAsync(other);
                }
            }
        }

        var expected = await _computer.ReadEverythingAsync();
        Assert.NotEmpty(await _computer.ReadDuelsAsync());
        Assert.Equal(expected, await _phone.ReadEverythingAsync());
        Assert.Equal(expected, await tablet.ReadEverythingAsync());
        await _computer.AssertScoresFollowEveryDuelAsync();
        Assert.Empty((await _phone.ReceiveAsync(tablet)).ChangedProfileIds);
    }

    private async Task LinkAsync(int duelCount)
    {
        await _computer.UseCatalogAsync();
        await _phone.UseCatalogAsync();
        await _phone.JoinAsync(_computer);
        await _computer.PlayAsync(duelCount);
    }
}

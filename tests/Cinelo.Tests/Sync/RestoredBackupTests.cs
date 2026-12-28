using Cinelo.Core.Cloud;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Profiles;

namespace Cinelo.Tests.Sync;

public sealed class RestoredBackupTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OldPhoneBackup_CatchesUpWithEverythingSentSince()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await PrepareAsync(computer, phone);
        await CopyAsync(phone, keepsLink: true);

        await ChangeEverythingAsync(phone, computer);
        using var reinstalled = await CreateAsync(server, 3);
        await RestoreAsync(phone, reinstalled, keepsLink: true);
        await reinstalled.Service.InitializeAsync("réinstallé", CancellationToken);
        Assert.True(reinstalled.Service.IsLinked);
        await SyncAllAsync(reinstalled, computer, phone);

        await AssertSameAsync(computer, reinstalled, phone);
        Assert.Equal(["Moi"], (await reinstalled.Profiles.GetAllAsync(CancellationToken)).Select(profile => profile.Name));
    }

    [Fact]
    public async Task OldStoreCopy_LinkedAgain_NeitherDoublesNorRevivesAnything()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await PrepareAsync(computer, phone);
        await CopyAsync(computer, keepsLink: false);

        await ChangeEverythingAsync(computer, phone);
        var expected = await phone.ReadDuelsAsync();
        using var reinstalled = await CreateAsync(server, 3);
        await RestoreAsync(computer, reinstalled, keepsLink: false);
        await reinstalled.Service.InitializeAsync("PC", CancellationToken);
        Assert.False(reinstalled.Service.IsLinked);
        await reinstalled.PlayAsync(2);

        var group = await reinstalled.RequestLinkAsync(phone);
        Assert.Equal("Autre", Assert.Single(group.ProfilesToPlace).Name);
        await reinstalled.Service.JoinAsync(group, new Dictionary<long, string>(), CancellationToken);
        await SyncAllAsync(reinstalled, phone);

        await AssertSameAsync(phone, reinstalled);
        var duels = (await phone.ReadDuelsAsync()).Where(line => line.StartsWith("Moi|", StringComparison.Ordinal)).ToList();
        Assert.Equal(expected.Count + 2, duels.Count);
        Assert.Equal(6, (await phone.GetProfileAsync("Autre")).DuelCount);
    }

    [Fact]
    public async Task OldStoreCopy_DoesNotBringBackDuelsErasedByAReset()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await PrepareAsync(computer, phone);
        await CopyAsync(computer, keepsLink: false);
        phone.Time.Advance(TimeSpan.FromHours(1));
        await phone.ResetAsync();
        await phone.PlayAsync(3);
        await SyncAllAsync(phone, computer);

        using var reinstalled = await CreateAsync(server, 3);
        await RestoreAsync(computer, reinstalled, keepsLink: false);
        await reinstalled.Service.InitializeAsync("PC", CancellationToken);
        await reinstalled.LinkAsync(phone);
        await SyncAllAsync(reinstalled, phone);

        Assert.Equal(3, (await reinstalled.GetProfileAsync("Moi")).DuelCount);
        await AssertSameAsync(phone, reinstalled);
    }

    private static async Task PrepareAsync(SyncDevice computer, SyncDevice phone)
    {
        await computer.PlayAsync(10);
        await computer.Profiles.AddAsync("Autre", ProfileKind.General, ProfileSource.Catalog, computer.Time.GetUtcNow(), CancellationToken);
        await computer.PlayAsync(6, "Autre");
        await phone.LinkAsync(computer);
        await SyncAllAsync(phone, computer);
    }

    private static async Task ChangeEverythingAsync(SyncDevice lost, SyncDevice other)
    {
        lost.Time.Advance(TimeSpan.FromHours(1));
        other.Time.Advance(TimeSpan.FromHours(1));
        await lost.UndoAsync();
        await lost.PlayAsync(4);
        await other.PlayAsync(3);
        await lost.Profiles.DeleteAsync((await lost.GetProfileAsync("Autre")).Id, CancellationToken);
        await SyncAllAsync(lost, other);
    }

    private static async Task AssertSameAsync(SyncDevice expected, params SyncDevice[] others)
    {
        await expected.AssertScoresFollowEveryDuelAsync();
        foreach (var other in others)
        {
            Assert.Equal(await expected.ReadEverythingAsync(), await other.ReadEverythingAsync());
        }
    }

    private static async Task SyncAllAsync(params SyncDevice[] devices)
    {
        for (var round = 0; round < 3; round++)
        {
            foreach (var device in devices)
            {
                await device.SyncAsync();
            }
        }
    }

    private static async Task CopyAsync(SyncDevice device, bool keepsLink)
    {
        using var backup = Open(device, device, "avant", keepsLink);
        Assert.Equal(CloudBackupSaveResult.Saved, await backup.SaveAsync(CancellationToken));
    }

    private static async Task RestoreAsync(SyncDevice source, SyncDevice target, bool keepsLink)
    {
        using var backup = Open(source, target, "après", keepsLink);
        await backup.RestoreAsync(backup.FindOther()!, CancellationToken);
    }

    private static CloudBackup Open(SyncDevice folder, SyncDevice device, string id, bool keepsLink) => new(
        new FolderCloudStore(Path.Combine(folder.Database.Directory, "copies")),
        device.Database.ConnectionFactory,
        new DatabaseMigrator(device.Database.ConnectionFactory, device.Database.BackupsDirectory, TimeProvider.System),
        id,
        Path.Combine(device.Database.Directory, "work"),
        device.Database.BackupsDirectory,
        TimeProvider.System,
        keepsLink,
        50_000_000);

    private static async Task<SyncDevice> CreateAsync(LocalServer server, int seed)
    {
        var device = new SyncDevice(seed);
        await device.UseCatalogAsync();
        await device.ConnectAsync(server.CreateClient());
        return device;
    }
}

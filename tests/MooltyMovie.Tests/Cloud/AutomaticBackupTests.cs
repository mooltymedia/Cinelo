using System.Text;
using MooltyMovie.Core.Cloud;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Data.Migrations;
using MooltyMovie.Core.Sync;
using MooltyMovie.Tests.Data;

namespace MooltyMovie.Tests.Cloud;

public sealed class AutomaticBackupTests : IDisposable
{
    private readonly TemporaryDatabase _documents = new();
    private readonly List<IDisposable> _installations = [];

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private string Folder => Path.Combine(_documents.Directory, "MooltyMovie");

    private string[] Copies => Directory.Exists(Folder) ? Directory.GetFiles(Folder) : [];

    public void Dispose()
    {
        _installations.ForEach(installation => installation.Dispose());
        _documents.Dispose();
    }

    [Fact]
    public async Task ReinstalledAppOffersTheCopyOnlyOnce()
    {
        var before = await InstallAsync();
        await PlayAsync(before, 3);
        await RunOnceAsync(before);

        var after = await InstallAsync();
        using (var backup = Open(after))
        {
            var entry = await backup.FindToOfferAsync(CancellationToken);
            Assert.Equal((1, 3), (entry?.Info.ProfileCount, entry?.Info.DuelCount));
            await backup.RestoreAsync(entry!, CancellationToken);
            backup.Confirm();
        }

        Assert.Equal(3, await after.ExecuteScalarAsync("SELECT COUNT(*) FROM duels"));
        Assert.Single(Copies);
        using var next = Open(after);
        Assert.Null(await next.FindToOfferAsync(CancellationToken));
    }

    [Fact]
    public async Task RefusedCopyIsKeptButNeverOfferedAgain()
    {
        var before = await InstallAsync();
        await PlayAsync(before, 3);
        await RunOnceAsync(before);

        var after = await InstallAsync();
        await RunOnceAsync(after);

        using var next = Open(after);
        Assert.Null(await next.FindToOfferAsync(CancellationToken));
        Assert.Single(Copies);
    }

    [Fact]
    public async Task ExistingRankingIsNeverReplaced()
    {
        var other = await InstallAsync();
        await PlayAsync(other, 3);
        await RunOnceAsync(other);

        var current = await InstallAsync();
        await PlayAsync(current, 1);
        using var backup = Open(current);
        Assert.Null(await backup.FindToOfferAsync(CancellationToken));
    }

    [Fact]
    public async Task NothingIsSavedBeforeTheQuestionIsAnswered()
    {
        var database = await InstallAsync();
        await PlayAsync(database, 1);
        using var backup = Open(database);

        backup.Start();
        await backup.StopAsync();

        Assert.Empty(Copies);
    }

    [Fact]
    public async Task LastDuelsAreSavedWhenClosing()
    {
        var database = await InstallAsync();
        using (var backup = Open(database))
        {
            backup.Confirm();
            backup.Start();
            await PlayAsync(database, 2);
            await backup.StopAsync();
        }

        var after = await InstallAsync();
        using var next = Open(after);
        Assert.Equal(2, (await next.FindToOfferAsync(CancellationToken))?.Info.DuelCount);
    }

    [Fact]
    public async Task UnreachableFolderDoesNotStopTheApp()
    {
        var database = await InstallAsync();
        await PlayAsync(database, 1);
        await File.WriteAllTextAsync(Folder, "", CancellationToken);

        await RunOnceAsync(database);

        Assert.Equal(1, await database.ExecuteScalarAsync("SELECT COUNT(*) FROM duels"));
    }

    [Fact]
    public async Task CopyNeverHoldsTheLinkWithOtherDevices()
    {
        var key = Encoding.ASCII.GetBytes("0123456789ABCDEFfedcba9876543210");
        var database = await InstallAsync();
        await PlayAsync(database, 1);
        var store = new SyncStore(database.ConnectionFactory, TimeProvider.System);
        await store.IdentifyDeviceAsync("PC", CancellationToken);
        await store.StartAsync("the-secret-group", key, CancellationToken);
        var linkedDevice = await store.GetStateAsync(CancellationToken);
        await RunOnceAsync(database);

        var path = Path.Combine(_documents.Directory, "copy.db");
        await using (var file = File.Create(path))
        {
            CloudBackupFile.Unpack(await File.ReadAllBytesAsync(Assert.Single(Copies), CancellationToken), file);
        }

        var content = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(path, CancellationToken));
        Assert.DoesNotContain(Encoding.ASCII.GetString(key), content, StringComparison.Ordinal);
        Assert.DoesNotContain("the-secret-group", content, StringComparison.Ordinal);
        Assert.True((await store.GetStateAsync(CancellationToken)).IsLinked);

        var after = await InstallAsync();
        using var backup = Open(after);
        await backup.RestoreAsync((await backup.FindToOfferAsync(CancellationToken))!, CancellationToken);
        var restored = new SyncStore(after.ConnectionFactory, TimeProvider.System);
        await restored.IdentifyDeviceAsync("PC", CancellationToken);
        var state = await restored.GetStateAsync(CancellationToken);
        Assert.False(state.IsLinked);
        Assert.NotEqual(linkedDevice.DeviceId, state.DeviceId);
    }

    private static async Task PlayAsync(TemporaryDatabase database, int count)
    {
        for (var index = 0; index < count; index++)
        {
            await database.ExecuteAsync(CloudBackupTests.AddDuelSql);
        }
    }

    private async Task RunOnceAsync(TemporaryDatabase database)
    {
        using var backup = Open(database);
        backup.Confirm();
        backup.Start();
        await backup.StopAsync();
    }

    private AutomaticBackup Open(TemporaryDatabase database) => new(
        Folder,
        new MooltyMoviePaths(database.Directory),
        database.ConnectionFactory,
        new DatabaseMigrator(database.ConnectionFactory, database.BackupsDirectory, TimeProvider.System),
        TimeProvider.System);

    private async Task<TemporaryDatabase> InstallAsync()
    {
        var database = new TemporaryDatabase();
        _installations.Add(database);
        await new DatabaseMigrator(database.ConnectionFactory, database.BackupsDirectory, TimeProvider.System).MigrateAsync(CancellationToken);
        await database.ExecuteAsync(
            """
            INSERT INTO movies (catalog_id, title, is_in_catalog, created_at, updated_at)
            VALUES ('Q1', 'Titanic', 1, '2026-12-26T10:00:00Z', '2026-12-26T10:00:00Z'), ('Q2', 'Gladiator', 1, '2026-12-26T10:00:00Z', '2026-12-26T10:00:00Z')
            """);
        return database;
    }
}

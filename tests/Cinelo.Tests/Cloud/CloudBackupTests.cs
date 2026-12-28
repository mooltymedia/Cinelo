using Cinelo.Core.Cloud;
using Cinelo.Core.Data.Migrations;
using Cinelo.Tests.Data;

namespace Cinelo.Tests.Cloud;

public sealed class CloudBackupTests : IDisposable
{
    internal const string AddDuelSql =
        """
        INSERT INTO duels (profile_id, left_movie_id, right_movie_id, winner_movie_id, left_elo_before, right_elo_before, left_elo_after, right_elo_after, created_at)
        VALUES (1, 1, 2, 1, 1500, 1500, 1520, 1480, '2026-12-26T10:00:00Z')
        """;

    private readonly MemoryCloudStore _store = new();
    private readonly List<Phone> _phones = [];

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public void Dispose() => _phones.ForEach(phone => phone.Dispose());

    [Fact]
    public async Task NewInstallationNeverSavesAnEmptyRanking()
    {
        var phone = await InstallAsync("a");

        Assert.Equal(CloudBackupSaveResult.NothingToSave, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Empty(_store.Keys);
    }

    [Fact]
    public async Task ReinstalledPhoneFindsItsRankingBack()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(3);
        await before.Database.ExecuteAsync("INSERT INTO profiles (name, kind, source, created_at, updated_at) SELECT 'Lou', 'child', source, created_at, created_at FROM profiles LIMIT 1");
        Assert.Equal(CloudBackupSaveResult.Saved, await before.Backup.SaveAsync(CancellationToken));

        var after = await InstallAsync("b");
        var found = after.Backup.FindOther();

        Assert.Equal((2, 3), (found?.Info.ProfileCount, found?.Info.DuelCount));
        await after.Backup.RestoreAsync(found!, CancellationToken);
        Assert.Equal(await before.DumpAsync(), await after.DumpAsync());
        Assert.Null(after.Backup.FindOther());
        Assert.Equal(3, after.Backup.FindOwn()?.DuelCount);
    }

    [Fact]
    public async Task UnchangedRankingIsNotSavedTwice()
    {
        var phone = await InstallAsync("a");
        await phone.PlayAsync(1);

        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(CloudBackupSaveResult.Unchanged, await phone.Backup.SaveAsync(CancellationToken));
        await phone.PlayAsync(1);
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
    }

    [Fact]
    public async Task FirstDuelsAfterReinstallationDoNotEraseTheOldBackup()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(5);
        await before.Backup.SaveAsync(CancellationToken);

        var after = await InstallAsync("b");
        await after.PlayAsync(1);
        await after.Backup.SaveAsync(CancellationToken);

        Assert.Equal(5, after.Backup.FindOther()?.Info.DuelCount);
        await after.Backup.RestoreAsync(after.Backup.FindOther()!, CancellationToken);
        Assert.Equal(5, await after.Backup.CountDuelsAsync(CancellationToken));
        Assert.Single(Directory.GetFiles(after.Database.BackupsDirectory, "cinelo-before-restore-*.db"));
    }

    [Fact]
    public async Task DamagedBackupLeavesTheRankingUntouched()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(2);
        await before.Backup.SaveAsync(CancellationToken);
        var content = _store.Read("backup.a")!;
        _store.Write("backup.a", content[..(content.Length / 2)]);
        _store.Write("backup.z", [1, 2, 3]);

        var after = await InstallAsync("b");
        await after.PlayAsync(1);
        var dump = await after.DumpAsync();

        await Assert.ThrowsAnyAsync<Exception>(() => after.Backup.RestoreAsync(after.Backup.FindOther()!, CancellationToken));
        Assert.Equal(dump, await after.DumpAsync());
    }

    [Fact]
    public async Task BackupFromANewerVersionIsNotOffered()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(1);
        await before.Database.ExecuteAsync("PRAGMA user_version = 999");
        await before.Backup.SaveAsync(CancellationToken);

        Assert.Null((await InstallAsync("b")).Backup.FindOther());
    }

    [Fact]
    public async Task OldestBackupLeavesWhenTheCloudIsFull()
    {
        var phone = await InstallAsync("a");
        await phone.PlayAsync(1);
        await phone.Backup.SaveAsync(CancellationToken);
        var filler = new byte[CloudBackup.Capacity];
        _store.Read("backup.a")!.CopyTo(filler, 0);
        _store.Write("backup.old", filler);

        await phone.PlayAsync(1);
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));

        Assert.Equal(["backup.a"], _store.Keys);
    }

    private async Task<Phone> InstallAsync(string id)
    {
        var phone = new Phone(_store, id);
        _phones.Add(phone);
        await phone.Migrator.MigrateAsync(CancellationToken);
        await phone.Database.ExecuteAsync(
            """
            INSERT INTO movies (catalog_id, title, is_in_catalog, is_present, created_at, updated_at)
            VALUES ('Q1', 'Titanic', 1, 0, '2026-12-26T10:00:00Z', '2026-12-26T10:00:00Z'), ('Q2', 'Gladiator', 1, 0, '2026-12-26T10:00:00Z', '2026-12-26T10:00:00Z')
            """);
        return phone;
    }

    private sealed class Phone : IDisposable
    {
        public Phone(ICloudStore store, string id)
        {
            Migrator = new DatabaseMigrator(Database.ConnectionFactory, Database.BackupsDirectory, TimeProvider.System);
            Backup = new CloudBackup(store, Database.ConnectionFactory, Migrator, id, Path.Combine(Database.Directory, "work"), Database.BackupsDirectory, TimeProvider.System);
        }

        public TemporaryDatabase Database { get; } = new();

        public DatabaseMigrator Migrator { get; }

        public CloudBackup Backup { get; }

        public async Task PlayAsync(int count)
        {
            for (var index = 0; index < count; index++)
            {
                await Database.ExecuteAsync(AddDuelSql);
            }
        }

        public Task<List<string>> DumpAsync() => Database.QueryStringsAsync(
            "SELECT 'p' || name || kind || source FROM profiles UNION ALL SELECT 'd' || id || winner_movie_id || left_elo_after FROM duels UNION ALL SELECT 'm' || title FROM movies ORDER BY 1");

        public void Dispose()
        {
            Backup.Dispose();
            Database.Dispose();
        }
    }

    private sealed class MemoryCloudStore : ICloudStore
    {
        private readonly SortedDictionary<string, byte[]> _contents = new(StringComparer.Ordinal);

        public event EventHandler? Changed;

        public bool IsSupported => true;

        public bool IsFull => false;

        public IReadOnlyList<string> Keys => [.. _contents.Keys];

        public byte[]? Read(string key) => _contents.GetValueOrDefault(key);

        public void Write(string key, byte[] content)
        {
            _contents[key] = content;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Remove(string key) => _contents.Remove(key);
    }
}

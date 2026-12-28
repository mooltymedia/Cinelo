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
    private readonly MemoryKeyring _keyring = new();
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
        using var clear = before.Open(isEncrypted: false);
        await clear.SaveAsync(CancellationToken);
        var content = _store.Read("backup.a")!;
        _store.Write("backup.a", content[..(content.Length / 2)]);
        _store.Write("backup.z", [1, 2, 3]);

        var after = await InstallAsync("b");
        await after.PlayAsync(1);
        var dump = await after.DumpAsync();
        var offer = after.Backup.FindOther();

        Assert.NotNull(offer);
        await Assert.ThrowsAnyAsync<Exception>(() => after.Backup.RestoreAsync(offer, CancellationToken));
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
    public async Task ErasedCopiesStayAwayUntilTheBackupIsTurnedBackOn()
    {
        var other = await InstallAsync("a");
        await other.PlayAsync(2);
        await other.Backup.SaveAsync(CancellationToken);
        var phone = await InstallAsync("b");
        await phone.PlayAsync(3);
        await phone.Backup.SaveAsync(CancellationToken);
        _store.Write("autre", [1]);
        var dump = await phone.DumpAsync();

        var saving = phone.Backup.SaveAsync(CancellationToken);
        await phone.Backup.EraseAsync(CancellationToken);
        await saving;

        Assert.Equal(["autre"], _store.Keys);
        Assert.Empty(_keyring.Keys);
        Assert.False(phone.Backup.HasCopies);
        Assert.Equal(CloudBackupSaveResult.Paused, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(["autre"], _store.Keys);
        Assert.Equal(dump, await phone.DumpAsync());

        phone.State.IsBackupPaused = false;
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(3, phone.Backup.FindOwn()?.DuelCount);
    }

    [Fact]
    public async Task WithoutTheCloudNothingIsClaimedAndNothingFails()
    {
        var phone = await InstallAsync("a");
        await phone.PlayAsync(3);
        await phone.Backup.SaveAsync(CancellationToken);
        var dump = await phone.DumpAsync();
        _store.IsSupported = false;

        Assert.Equal(CloudBackupSaveResult.Unsupported, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Null(phone.Backup.FindOwn());
        Assert.Null(phone.Backup.FindOther());
        Assert.False(phone.Backup.HasCopies);
        await phone.Backup.EraseAsync(CancellationToken);
        Assert.Equal(dump, await phone.DumpAsync());

        _store.IsSupported = true;
        phone.State.IsBackupPaused = false;
        await phone.PlayAsync(1);
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(4, phone.Backup.FindOwn()?.DuelCount);
    }

    [Fact]
    public async Task AnotherAccountGetsItsOwnCopyAndTheOldOfferChangesNothing()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(5);
        await before.Backup.SaveAsync(CancellationToken);
        var phone = await InstallAsync("b");
        await phone.PlayAsync(2);
        await phone.Backup.SaveAsync(CancellationToken);
        var offer = phone.Backup.FindOther()!;
        var dump = await phone.DumpAsync();

        Assert.True(phone.Backup.Contains(offer));
        _store.Clear();
        Assert.False(phone.Backup.Contains(offer));

        await Assert.ThrowsAsync<InvalidDataException>(() => phone.Backup.RestoreAsync(offer, CancellationToken));
        Assert.Equal(dump, await phone.DumpAsync());
        Assert.Null(phone.Backup.FindOwn());
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(["backup.b"], _store.Keys);
    }

    [Fact]
    public async Task ARestoredRankingStaysEvenIfTheCloudThenRefusesTheNewCopy()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(5);
        await before.Backup.SaveAsync(CancellationToken);
        var phone = await InstallAsync("b");
        _store.RefusesWrites = true;

        await phone.Backup.RestoreAsync(phone.Backup.FindOther()!, CancellationToken);

        Assert.Equal(await before.DumpAsync(), await phone.DumpAsync());
        Assert.Equal(["backup.a"], _store.Keys);
    }

    [Fact]
    public async Task AfterACloudWhereEveryCallFailsTheRankingIsIntactAndTheBackupWorksAgain()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(5);
        await before.Backup.SaveAsync(CancellationToken);
        var phone = await InstallAsync("b");
        await phone.PlayAsync(2);
        var offer = phone.Backup.FindOther()!;
        var dump = await phone.DumpAsync();

        _store.Fails = true;
        Assert.Throws<IOException>(() => phone.Backup.FindOwn());
        Assert.Throws<IOException>(() => phone.Backup.FindOther());
        Assert.Throws<IOException>(() => phone.Backup.HasCopies);
        await Assert.ThrowsAsync<IOException>(() => phone.Backup.SaveAsync(CancellationToken));
        await Assert.ThrowsAsync<IOException>(() => phone.Backup.RestoreAsync(offer, CancellationToken));
        await Assert.ThrowsAsync<IOException>(() => phone.Backup.EraseAsync(CancellationToken));
        Assert.Equal(dump, await phone.DumpAsync());

        _store.Fails = false;
        Assert.Equal(CloudBackupSaveResult.Paused, await phone.Backup.SaveAsync(CancellationToken));
        phone.State.IsBackupPaused = false;
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(2, phone.Backup.FindOwn()?.DuelCount);
    }

    [Fact]
    public async Task AFullCloudGetsTheSameCopyAgainUntilItHasRoom()
    {
        var phone = await InstallAsync("a");
        await phone.PlayAsync(2);
        await phone.Backup.SaveAsync(CancellationToken);

        _store.Refuse();
        Assert.True(phone.Backup.IsFull);
        _store.IsFull = false;
        using var restarted = phone.Open();

        Assert.True(restarted.IsFull);
        Assert.Equal(CloudBackupSaveResult.Saved, await restarted.SaveAsync(CancellationToken));
        Assert.False(restarted.IsFull);
        Assert.Equal(CloudBackupSaveResult.Unchanged, await restarted.SaveAsync(CancellationToken));
        _store.Refuse();
        await restarted.EraseAsync(CancellationToken);
        Assert.False(restarted.IsFull);
        Assert.True(phone.Backup.IsPaused);
        _store.IsFull = false;
        Assert.Equal(CloudBackupSaveResult.Saved, await restarted.ResumeAsync(CancellationToken));
        Assert.Equal(CloudBackupSaveResult.Unchanged, await phone.Backup.SaveAsync(CancellationToken));
    }

    [Fact]
    public async Task ANoticeFromTheCloudNeverThrows()
    {
        var phone = await InstallAsync("a");
        _store.Fails = true;

        _store.Refuse();

        Assert.False(phone.Backup.IsFull);
    }

    [Fact]
    public async Task OldestBackupLeavesWhenTheCloudIsFull()
    {
        var phone = await InstallAsync("a");
        await phone.PlayAsync(1);
        await phone.Backup.SaveAsync(CancellationToken);
        var filler = new byte[CloudBackup.Capacity];
        CloudBackupFile.Pack(phone.Backup.FindOwn()!, [1, 2, 3]).CopyTo(filler, 0);
        _store.Write("backup.old", filler);

        await phone.PlayAsync(1);
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));

        Assert.Equal(["backup.a"], _store.Keys);
    }

    [Fact]
    public async Task TheCopyShowsNothingReadableAndKeepsOneKey()
    {
        var phone = await InstallAsync("a");
        await phone.PlayAsync(2);
        await phone.Backup.SaveAsync(CancellationToken);
        var content = _store.Read("backup.a")!;
        var (id, key) = Assert.Single(_keyring.Keys);

        Assert.True(CloudBackupSeal.IsSealed(content));
        Assert.Null(CloudBackupFile.ReadInfo(content));
        Assert.Equal(-1, content.AsSpan().IndexOf("DuelCount"u8));
        Assert.Equal(-1, content.AsSpan().IndexOf(key));

        await phone.PlayAsync(1);
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(id, Assert.Single(_keyring.Keys).Key);
        Assert.Equal(3, phone.Backup.FindOwn()?.DuelCount);
    }

    [Fact]
    public async Task WithoutItsKeyTheCopyIsLockedKeptAndReadableOnceTheKeyArrives()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(5);
        await before.Backup.SaveAsync(CancellationToken);
        var (id, key) = Assert.Single(_keyring.Keys);
        _keyring.Keys.Clear();
        var phone = await InstallAsync("b");

        Assert.True(phone.Backup.HasLockedCopy());
        Assert.Null(phone.Backup.FindOther());
        _keyring.Fails = true;
        Assert.True(phone.Backup.HasLockedCopy());
        _keyring.Fails = false;
        await phone.PlayAsync(1);
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(["backup.a", "backup.b"], _store.Keys);

        _keyring.Keys.Add(id, key);
        Assert.False(phone.Backup.HasLockedCopy());
        await phone.Backup.RestoreAsync(phone.Backup.FindOther()!, CancellationToken);
        Assert.Equal(await before.DumpAsync(), await phone.DumpAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AKeychainOutOfOrderSendsNothingAndKeepsTheOlderCopy(bool fails)
    {
        var phone = await InstallAsync("a");
        await phone.PlayAsync(2);
        _keyring.Fails = fails;
        _keyring.Forgets = !fails;
        await Assert.ThrowsAsync<InvalidOperationException>(() => phone.Backup.SaveAsync(CancellationToken));
        Assert.Empty(_store.Keys);

        _keyring.Fails = _keyring.Forgets = false;
        await phone.Backup.SaveAsync(CancellationToken);
        var content = _store.Read("backup.a");
        await phone.PlayAsync(1);
        _keyring.Fails = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => phone.Backup.SaveAsync(CancellationToken));
        Assert.Same(content, _store.Read("backup.a"));

        _keyring.Fails = false;
        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Single(_keyring.Keys);
    }

    [Fact]
    public async Task ALostKeyIsReplacedAtTheNextSave()
    {
        var phone = await InstallAsync("a");
        await phone.PlayAsync(2);
        await phone.Backup.SaveAsync(CancellationToken);
        _keyring.Keys.Clear();

        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));
        Assert.Equal(2, phone.Backup.FindOwn()?.DuelCount);
    }

    [Fact]
    public async Task ClearCopiesFromAnOlderVersionAreReadThenEncrypted()
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(5);
        var phone = await InstallAsync("b");
        await phone.PlayAsync(2);
        using (var clearBefore = before.Open(isEncrypted: false))
        using (var clearPhone = phone.Open(isEncrypted: false))
        {
            await clearBefore.SaveAsync(CancellationToken);
            await clearPhone.SaveAsync(CancellationToken);
        }

        Assert.All(_store.Keys, key => Assert.False(CloudBackupSeal.IsSealed(_store.Read(key))));
        Assert.Equal((2, 5), (phone.Backup.FindOwn()?.DuelCount, phone.Backup.FindOther()?.Info.DuelCount));

        Assert.Equal(CloudBackupSaveResult.Saved, await phone.Backup.SaveAsync(CancellationToken));

        Assert.Equal(["backup.a", "backup.b"], _store.Keys);
        Assert.All(_store.Keys, key => Assert.True(CloudBackupSeal.IsSealed(_store.Read(key))));
        await phone.Backup.RestoreAsync(phone.Backup.FindOther()!, CancellationToken);
        Assert.Equal(await before.DumpAsync(), await phone.DumpAsync());
    }

    [Theory]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(-1)]
    public async Task AChangedCopyIsNeverOffered(int position)
    {
        var before = await InstallAsync("a");
        await before.PlayAsync(2);
        await before.Backup.SaveAsync(CancellationToken);
        var content = _store.Read("backup.a")!;
        content[position < 0 ? content.Length - 1 : position] ^= 1;

        Assert.Null((await InstallAsync("b")).Backup.FindOther());
    }

    private async Task<Phone> InstallAsync(string id)
    {
        var phone = new Phone(_store, _keyring, id);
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
        private readonly ICloudStore _store;
        private readonly IBackupKeyring _keyring;
        private readonly string _id;

        public Phone(ICloudStore store, IBackupKeyring keyring, string id)
        {
            _store = store;
            _keyring = keyring;
            _id = id;
            Migrator = new DatabaseMigrator(Database.ConnectionFactory, Database.BackupsDirectory, TimeProvider.System);
            Backup = Open();
        }

        public TemporaryDatabase Database { get; } = new();

        public DatabaseMigrator Migrator { get; }

        public CloudBackup Backup { get; }

        public CloudBackupState State { get; } = new();

        public CloudBackup Open(bool isEncrypted = true) => new(
            _store,
            Database.ConnectionFactory,
            Migrator,
            _id,
            Path.Combine(Database.Directory, "work"),
            Database.BackupsDirectory,
            TimeProvider.System,
            state: State,
            keyring: isEncrypted ? _keyring : null);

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

    private sealed class MemoryKeyring : IBackupKeyring
    {
        public Dictionary<string, byte[]> Keys { get; } = [];

        public bool Fails { get; set; }

        public bool Forgets { get; set; }

        public byte[]? Read(string id) => Fails ? throw new InvalidOperationException("The keychain is out of order.") : Keys.GetValueOrDefault(id);

        public void Write(string id, byte[] key)
        {
            Read(id);
            if (!Forgets)
            {
                Keys.Add(id, key);
            }
        }

        public void Clear()
        {
            Read(string.Empty);
            Keys.Clear();
        }
    }

    private sealed class MemoryCloudStore : ICloudStore
    {
        private readonly SortedDictionary<string, byte[]> _contents = new(StringComparer.Ordinal);

        public event EventHandler? Changed;

        public bool Fails { get; set; }

        public bool IsSupported
        {
            get => Check(field);
            set;
        } = true;

        public bool RefusesWrites { get; set; }

        public bool IsFull
        {
            get => Check(field);
            set;
        }

        public IReadOnlyList<string> Keys => Check<IReadOnlyList<string>>([.. _contents.Keys]);

        public byte[]? Read(string key) => Check(_contents.GetValueOrDefault(key));

        public void Write(string key, byte[] content)
        {
            if (RefusesWrites || Fails)
            {
                throw new IOException("The cloud refuses.");
            }

            IsFull = false;
            _contents[key] = content;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Remove(string key) => Check(_contents.Remove(key));

        public void Clear() => _contents.Clear();

        public void Refuse()
        {
            IsFull = true;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private T Check<T>(T value) => Fails ? throw new IOException("The cloud does not answer.") : value;
    }
}

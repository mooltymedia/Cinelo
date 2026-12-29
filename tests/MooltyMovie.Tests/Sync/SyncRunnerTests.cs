namespace MooltyMovie.Tests.Sync;

public sealed class SyncRunnerTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StopThenStart_PausesAndResumesTheSync()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await phone.LinkAsync(computer);
        using var runner = new Core.Sync.SyncRunner(phone.Service);

        runner.Start();
        runner.Start();
        Assert.True(runner.IsRunning);
        await computer.PlayAsync(1);
        await computer.SyncAsync();
        await WaitForDuelsAsync(phone, 1);

        await runner.StopAsync();
        Assert.False(runner.IsRunning);
        await computer.PlayAsync(1);
        await computer.SyncAsync();
        Assert.Single(await phone.ReadDuelsAsync());

        _ = runner.StopAsync();
        runner.Start();
        await WaitForDuelsAsync(phone, 2);
        runner.Dispose();
        Assert.False(runner.IsRunning);
        runner.Start();
        Assert.False(runner.IsRunning);
    }

    [Fact]
    public async Task ReplacingTheDatabase_IsNoticedByTheService()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await phone.LinkAsync(computer);
        var copy = Path.Combine(phone.Database.Directory, "copie.db");
        await phone.Database.ExecuteAsync($"VACUUM INTO '{copy}'");
        using var restored = new SyncDevice(3);
        await restored.ConnectAsync(server.CreateClient());
        Assert.False(restored.Service.IsLinked);

        await using (var source = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={copy};Pooling=False"))
        await using (var target = await restored.Database.ConnectionFactory.OpenConnectionAsync(CancellationToken))
        {
            await source.OpenAsync(CancellationToken);
            source.BackupDatabase(target);
        }

        var notifications = 0;
        restored.Service.StatusChanged += (_, _) => notifications++;
        await restored.Service.InitializeAsync("ailleurs", CancellationToken);

        Assert.True(restored.Service.IsLinked);
        Assert.Equal(1, notifications);
        await phone.PlayAsync(2);
        await phone.SyncAsync();
        await restored.SyncAsync();
        Assert.Equal(2, (await restored.ReadDuelsAsync()).Count);
    }

    private static async Task<SyncDevice> CreateAsync(LocalServer server, int seed)
    {
        var device = new SyncDevice(seed);
        await device.UseCatalogAsync();
        await device.ConnectAsync(server.CreateClient());
        return device;
    }

    private static async Task WaitForDuelsAsync(SyncDevice device, int count)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if ((await device.ReadDuelsAsync()).Count == count)
            {
                return;
            }

            device.Time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(50, CancellationToken);
        }

        Assert.Fail("The duels never came.");
    }
}

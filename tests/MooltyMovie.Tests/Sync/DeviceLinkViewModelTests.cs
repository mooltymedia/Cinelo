using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Sync;

namespace MooltyMovie.Tests.Sync;

public sealed class DeviceLinkViewModelTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ShowingACodeAndTypingIt_LinksBothDevices()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(4);
        using var host = new DeviceLinkViewModel(computer.Service, computer.Time);
        using var guest = new DeviceLinkViewModel(phone.Service, phone.Time);

        var inviting = host.OpenAsync();
        await WaitAsync(() => host.Code.Length > 0);
        Assert.True(host.IsInvitePage);
        Assert.NotNull(host.Qr);

        guest.ShowJoinCommand.Execute(null);
        Assert.False(guest.RequestJoinCommand.CanExecute(null));
        guest.JoinCode = host.Code.ToLowerInvariant();
        await guest.RequestJoinCommand.ExecuteAsync(null);
        await inviting;

        Assert.True(host.IsLinkedPage);
        Assert.True(guest.IsLinkedPage);
        Assert.Equal(Strings.Devices_StatusUpToDate, guest.Status);
        Assert.Equal(4, (await phone.ReadDuelsAsync()).Count);

        guest.AskLeaveCommand.Execute(null);
        await guest.LeaveCommand.ExecuteAsync(null);
        Assert.Equal(DeviceLinkPage.None, guest.Page);
        Assert.False(guest.IsLinked);
        Assert.True(host.IsLinked);
    }

    [Fact]
    public async Task ADeviceWithDuels_MustSayWhereTheyGo()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        await computer.PlayAsync(4);
        await phone.PlayAsync(3);
        using var host = new DeviceLinkViewModel(computer.Service, computer.Time);
        using var guest = new DeviceLinkViewModel(phone.Service, phone.Time);
        var inviting = host.OpenAsync();
        await WaitAsync(() => host.Code.Length > 0);

        guest.ShowJoinCommand.Execute(null);
        guest.JoinCode = host.Code;
        await guest.RequestJoinCommand.ExecuteAsync(null);
        await inviting;

        Assert.True(guest.IsPlacePage);
        Assert.False(guest.IsLinked);
        Assert.False(guest.ConfirmPlacementCommand.CanExecute(null));
        var placement = Assert.Single(guest.Placements);
        Assert.Equal(2, placement.Options.Count);

        placement.Selected = placement.Options[0];
        await guest.ConfirmPlacementCommand.ExecuteAsync(null);

        Assert.True(guest.IsLinkedPage);
        Assert.Equal(7, (await phone.ReadDuelsAsync()).Count);
    }

    [Fact]
    public async Task ClosingTheWindow_ForgetsTheCode()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        using var phone = await CreateAsync(server, 2);
        using var host = new DeviceLinkViewModel(computer.Service, computer.Time);
        using var guest = new DeviceLinkViewModel(phone.Service, phone.Time);
        var inviting = host.OpenAsync();
        await WaitAsync(() => host.Code.Length > 0);
        var code = host.Code;

        host.Close();
        await inviting;
        guest.ShowJoinCommand.Execute(null);
        guest.JoinCode = code;
        await guest.RequestJoinCommand.ExecuteAsync(null);

        Assert.False(computer.Service.IsLinked);
        Assert.Equal(string.Empty, host.Code);
        Assert.Equal(Strings.Devices_UnknownCode, guest.ErrorMessage);
        Assert.True(guest.IsJoinPage);
    }

    [Fact]
    public async Task WithoutTheServer_SaysSoAndOffersToRetry()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateAsync(server, 1);
        await server.StopAsync();
        using var host = new DeviceLinkViewModel(computer.Service, computer.Time);

        await host.OpenAsync();

        Assert.Equal(Strings.Devices_Offline, host.ErrorMessage);
        Assert.True(host.CanRetryInvite);
        Assert.False(host.IsLinked);
    }

    private static async Task<SyncDevice> CreateAsync(LocalServer server, int seed)
    {
        var device = new SyncDevice(seed);
        await device.UseCatalogAsync();
        await device.ConnectAsync(server.CreateClient());
        return device;
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 200 && !condition(); attempt++)
        {
            await Task.Delay(50, CancellationToken);
        }

        Assert.True(condition());
    }
}

using MooltyMovie.Core.Movies;

namespace MooltyMovie.Tests.Sync;

public sealed class UndoResetTests : IDisposable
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
    public async Task UndoBringsBackTheSameRanking()
    {
        await _computer.UseCatalogAsync();
        await _computer.PlayAsync(60);
        await _computer.ExcludeAsync(Titanic, MovieExclusion.NotSeen);
        var before = await _computer.ReadFiguresAsync();

        await _computer.ResetAsync();
        Assert.Equal(60, await _computer.CountErasedDuelsAsync());
        Assert.Equal(0, await _computer.Duels.CountDecidedAsync(1, CancellationToken));

        await _computer.UndoResetAsync();

        Assert.Equal(before, await _computer.ReadFiguresAsync());
        Assert.Equal(60, await _computer.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.Equal(0, await _computer.CountErasedDuelsAsync());
    }

    [Fact]
    public async Task DuelsPlayedSinceTheResetAreKeptAndStayTheLastOnes()
    {
        await _computer.UseCatalogAsync();
        await _computer.PlayAsync(40);
        await _computer.ResetAsync();
        await _computer.PlayAsync(5);
        var last = (await _computer.ReadDuelsAsync())[^1].Split('|')[1];

        await _computer.UndoResetAsync();

        Assert.Equal(45, await _computer.Duels.CountDecidedAsync(1, CancellationToken));
        Assert.Equal(last, (await _computer.ReadDuelsAsync())[^1].Split('|')[1]);
        await _computer.AssertScoresFollowEveryDuelAsync();
    }

    [Fact]
    public async Task LinkedDeviceGetsTheRankingBack()
    {
        await LinkAsync(30);
        var before = await _computer.ReadFiguresAsync();
        await _computer.ResetAsync();
        await _phone.ReceiveAsync(_computer);
        Assert.Equal(0, await _phone.Duels.CountDecidedAsync(1, CancellationToken));

        await _computer.UndoResetAsync();
        await _phone.ReceiveAsync(_computer);

        Assert.Equal(before, await _phone.ReadFiguresAsync());
        Assert.Equal(await _computer.ReadEverythingAsync(), await _phone.ReadEverythingAsync());
    }

    [Fact]
    public async Task UndoOnBothDevicesDoesNotCountTheDuelsTwice()
    {
        await LinkAsync(30);
        var before = await _computer.ReadFiguresAsync();
        await _computer.ResetAsync();
        await _phone.ResetAsync();
        await _computer.UndoResetAsync();
        await _phone.UndoResetAsync();

        await _phone.ReceiveAsync(_computer);
        await _computer.ReceiveAsync(_phone);
        await _phone.ReceiveAsync(_computer);

        Assert.Equal(before, await _computer.ReadFiguresAsync());
        Assert.Equal(before, await _phone.ReadFiguresAsync());
        Assert.Equal(30, await _computer.Duels.CountDecidedAsync(1, CancellationToken));
    }

    [Fact]
    public async Task UndoIsOfferedForThirtyDays()
    {
        await _computer.UseCatalogAsync();
        await _computer.PlayAsync(3);
        await _computer.ResetAsync();

        _computer.Time.Advance(TimeSpan.FromDays(29));
        Assert.Equal(3, await _computer.CountErasedDuelsAsync());

        _computer.Time.Advance(TimeSpan.FromDays(2));
        Assert.Equal(0, await _computer.CountErasedDuelsAsync());
    }

    private async Task LinkAsync(int duelCount)
    {
        await _computer.UseCatalogAsync();
        await _phone.UseCatalogAsync();
        await _computer.PlayAsync(duelCount);
        await _phone.JoinAsync(_computer);
        await _phone.ReceiveAsync(_computer);
    }
}

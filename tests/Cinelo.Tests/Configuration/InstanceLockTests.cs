using Cinelo.Core.Configuration;

namespace Cinelo.Tests.Configuration;

public sealed class InstanceLockTests
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cinelo-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void TryAcquire_AllowsOneInstancePerDataDirectory()
    {
        using var first = InstanceLock.TryAcquire(_directory);
        using var other = InstanceLock.TryAcquire(_directory + "-other");

        Assert.NotNull(first);
        Assert.NotNull(other);
        Assert.Null(InstanceLock.TryAcquire(_directory));
        Assert.Null(InstanceLock.TryAcquire(_directory.ToUpperInvariant() + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void TryAcquire_AfterTheFirstIsClosed_Succeeds()
    {
        InstanceLock.TryAcquire(_directory)!.Dispose();

        using var next = InstanceLock.TryAcquire(_directory);

        Assert.NotNull(next);
    }

    [Fact]
    public void AcquireOrShowExisting_AsksTheOpenInstanceToShow()
    {
        using var first = InstanceLock.TryAcquire(_directory)!;
        var showCount = 0;
        first.OnShowRequested(confirm =>
        {
            Interlocked.Increment(ref showCount);
            confirm();
        });

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var result = InstanceLock.AcquireOrShowExisting(_directory, TimeSpan.FromSeconds(10));

            Assert.Null(result.Lock);
            Assert.True(result.ExistingWasShown);
            Assert.Equal(attempt, showCount);
        }
    }

    [Fact]
    public async Task AcquireOrShowExisting_WhenTheOpenInstanceIsClosing_TakesItsPlace()
    {
        var first = InstanceLock.TryAcquire(_directory)!;
        var next = Task.Run(() => InstanceLock.AcquireOrShowExisting(_directory, TimeSpan.FromSeconds(10)), TestContext.Current.CancellationToken);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        first.Dispose();

        var result = await next;

        using (result.Lock)
        {
            Assert.NotNull(result.Lock);
            Assert.False(result.ExistingWasShown);
        }
    }

    [Fact]
    public void AcquireOrShowExisting_WhenTheOpenInstanceDoesNotAnswer_GivesUp()
    {
        using var first = InstanceLock.TryAcquire(_directory);

        var result = InstanceLock.AcquireOrShowExisting(_directory, TimeSpan.FromMilliseconds(300));

        Assert.Null(result.Lock);
        Assert.False(result.ExistingWasShown);
    }
}

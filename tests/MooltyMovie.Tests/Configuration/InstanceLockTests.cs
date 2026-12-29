using MooltyMovie.Core.Configuration;

namespace MooltyMovie.Tests.Configuration;

public sealed class InstanceLockTests
{
    private static readonly TimeSpan LongTimeout = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(300);

    private readonly string _name = $"Tests-{Guid.NewGuid():N}";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mooltymovie-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void AcquireOrShowExisting_AllowsOneInstanceWhateverTheDataDirectory()
    {
        using var first = Acquire(_name, _directory).Lock;

        Assert.NotNull(first);
        Assert.Null(Acquire(_name, _directory + "-other").Lock);
    }

    [Fact]
    public void AcquireOrShowExisting_AllowsOneInstancePerDataDirectoryWhateverTheName()
    {
        using var first = Acquire(_name, _directory).Lock;
        using var other = Acquire(_name + "-other", _directory + "-other").Lock;

        Assert.NotNull(first);
        Assert.NotNull(other);
        Assert.Null(Acquire(_name + "-third", _directory.ToUpperInvariant() + Path.DirectorySeparatorChar).Lock);
    }

    [Fact]
    public void AcquireOrShowExisting_AfterARefusal_KeepsNothing()
    {
        using var first = Acquire(_name, _directory).Lock;
        Assert.Null(Acquire(_name + "-other", _directory).Lock);

        using var next = Acquire(_name + "-other", _directory + "-other").Lock;

        Assert.NotNull(next);
    }

    [Fact]
    public void AcquireOrShowExisting_WhenRefused_NeverReadsTheDataDirectory()
    {
        using var first = Acquire(_name, _directory).Lock;

        var result = InstanceLock.AcquireOrShowExisting(_name, () => throw new InvalidOperationException(), ShortTimeout);

        Assert.Null(result.Lock);
    }

    [Fact]
    public void AcquireOrShowExisting_WhenTheDataDirectoryCannotBeRead_KeepsNothing()
    {
        Assert.Throws<IOException>(() => InstanceLock.AcquireOrShowExisting(_name, () => throw new IOException(), ShortTimeout));

        using var next = Acquire(_name, _directory).Lock;

        Assert.NotNull(next);
    }

    [Fact]
    public void AcquireOrShowExisting_AfterTheFirstIsClosed_Succeeds()
    {
        Acquire(_name, _directory).Lock!.Dispose();

        using var next = Acquire(_name, _directory).Lock;

        Assert.NotNull(next);
    }

    [Theory]
    [InlineData("", "-other")]
    [InlineData("-other", "")]
    public void AcquireOrShowExisting_AsksTheOpenInstanceToShow(string nameSuffix, string directorySuffix)
    {
        using var first = Acquire(_name, _directory).Lock!;
        var showCount = 0;
        first.OnShowRequested(confirm =>
        {
            Interlocked.Increment(ref showCount);
            confirm();
        });

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var result = InstanceLock.AcquireOrShowExisting(_name + nameSuffix, () => _directory + directorySuffix, LongTimeout);

            Assert.Null(result.Lock);
            Assert.True(result.ExistingWasShown);
            Assert.True(showCount >= attempt);
        }
    }

    [Fact]
    public void AcquireOrShowExisting_WhenAnOlderVersionUsesTheSameData_AsksItToShow()
    {
        using var older = InstanceSignals.TryAcquire(InstanceLock.DirectoryName(_directory))!;
        older.OnShowRequested(confirm => confirm());

        var result = InstanceLock.AcquireOrShowExisting(_name, () => _directory, LongTimeout);

        Assert.Null(result.Lock);
        Assert.True(result.ExistingWasShown);
    }

    [Fact]
    public async Task AcquireOrShowExisting_WhenTheOpenInstanceIsClosing_TakesItsPlace()
    {
        var first = Acquire(_name, _directory).Lock!;
        var next = Task.Run(() => InstanceLock.AcquireOrShowExisting(_name, () => _directory, LongTimeout), TestContext.Current.CancellationToken);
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
    public async Task AcquireOrShowExisting_WhenStartedManyTimesAtOnce_LetsOnlyOneIn()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Task.Run(
            () =>
            {
                var result = InstanceLock.AcquireOrShowExisting(_name, () => $"{_directory}-{index}", LongTimeout);
                result.Lock?.OnShowRequested(confirm => confirm());
                return result;
            },
            TestContext.Current.CancellationToken)));

        using var only = Assert.Single(results, result => result.Lock is not null).Lock;
        Assert.All(results.Where(result => result.Lock is null), result => Assert.True(result.ExistingWasShown));
    }

    [Fact]
    public void AcquireOrShowExisting_WhenTheOpenInstanceDoesNotAnswer_GivesUp()
    {
        using var first = Acquire(_name, _directory).Lock;

        var result = Acquire(_name, _directory);

        Assert.Null(result.Lock);
        Assert.False(result.ExistingWasShown);
    }

    private static InstanceLockResult Acquire(string name, string directory) =>
        InstanceLock.AcquireOrShowExisting(name, () => directory, ShortTimeout);
}

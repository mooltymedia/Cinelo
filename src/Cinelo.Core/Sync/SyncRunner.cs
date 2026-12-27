namespace Cinelo.Core.Sync;

public sealed class SyncRunner(SyncService sync) : IDisposable
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;

    public bool IsRunning => _loop is { IsCompleted: false };

    public void Start()
    {
        if (sync.IsAvailable)
        {
            _loop ??= Task.Run(() => sync.RunAsync(_stop.Token));
        }
    }

    public void Dispose()
    {
        _stop.Cancel();

        try
        {
            _loop?.Wait(StopTimeout);
        }
        catch (AggregateException)
        {
            _loop = null;
        }

        _stop.Dispose();
    }
}

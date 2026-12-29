namespace MooltyMovie.Core.Sync;

public sealed class SyncRunner(SyncService sync) : IDisposable
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    private readonly Lock _lock = new();
    private CancellationTokenSource? _stop;
    private Task _loop = Task.CompletedTask;
    private bool _isDisposed;

    public bool IsRunning => !_loop.IsCompleted;

    public void Start()
    {
        lock (_lock)
        {
            if (_isDisposed || _stop is not null || !sync.IsAvailable)
            {
                return;
            }

            var stop = _stop = new CancellationTokenSource();
            var previous = _loop;
            _loop = Task.Run(async () =>
            {
                using (stop)
                {
                    await previous;
                    await sync.RunAsync(stop.Token);
                }
            });
        }
    }

    public Task StopAsync()
    {
        lock (_lock)
        {
            _stop?.Cancel();
            _stop = null;
            return _loop;
        }
    }

    public void Dispose()
    {
        _isDisposed = true;

        try
        {
            StopAsync().Wait(StopTimeout);
        }
        catch (AggregateException)
        {
            _loop = Task.CompletedTask;
        }
    }
}

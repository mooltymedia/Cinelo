using System.Diagnostics;

namespace MooltyMovie.Core.Configuration;

internal sealed class InstanceSignals : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showRequested;
    private readonly EventWaitHandle _shown;
    private RegisteredWaitHandle? _registration;

    private InstanceSignals(Mutex mutex, string name)
    {
        _mutex = mutex;
        _showRequested = CreateShowRequested(name);
        _shown = CreateShown(name);
    }

    public static InstanceSignals? TryAcquire(string name)
    {
        try
        {
            var mutex = new Mutex(false, name, out var isFirst);
            if (isFirst)
            {
                return new InstanceSignals(mutex, name);
            }

            mutex.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static InstanceSignals? AcquireOrShowExisting(string name, TimeSpan timeout, out bool existingWasShown)
    {
        existingWasShown = false;
        if (TryAcquire(name) is { } free)
        {
            return free;
        }

        try
        {
            using var showRequested = CreateShowRequested(name);
            using var shown = CreateShown(name);
            shown.Reset();

            var elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < timeout)
            {
                showRequested.Set();
                if (shown.WaitOne(RetryDelay))
                {
                    existingWasShown = true;
                    return null;
                }

                if (TryAcquire(name) is { } released)
                {
                    return released;
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
        }

        return null;
    }

    public void OnShowRequested(Action<Action> show) =>
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _showRequested,
            (_, _) => show(ConfirmShown),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

    public void Dispose()
    {
        _registration?.Unregister(null);
        _mutex.Dispose();
        _showRequested.Dispose();
        _shown.Dispose();
    }

    private void ConfirmShown()
    {
        try
        {
            _shown.Set();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static EventWaitHandle CreateShowRequested(string name) => new(false, EventResetMode.AutoReset, $"{name}.Show");

    private static EventWaitHandle CreateShown(string name) => new(false, EventResetMode.AutoReset, $"{name}.Shown");
}

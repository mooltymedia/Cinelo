using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Cinelo.Core.Configuration;

public sealed class InstanceLock : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showRequested;
    private readonly EventWaitHandle _shown;
    private RegisteredWaitHandle? _registration;

    private InstanceLock(Mutex mutex, string name)
    {
        _mutex = mutex;
        _showRequested = CreateShowRequested(name);
        _shown = CreateShown(name);
    }

    public static InstanceLock? TryAcquire(string dataDirectory) => TryAcquireNamed(NameOf(dataDirectory));

    public static InstanceLockResult AcquireOrShowExisting(string dataDirectory, TimeSpan timeout)
    {
        var name = NameOf(dataDirectory);
        if (TryAcquireNamed(name) is { } free)
        {
            return new InstanceLockResult(free, false);
        }

        try
        {
            using var showRequested = CreateShowRequested(name);
            using var shown = CreateShown(name);
            shown.Reset();
            showRequested.Set();

            var elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < timeout)
            {
                if (shown.WaitOne(RetryDelay))
                {
                    return new InstanceLockResult(null, true);
                }

                if (TryAcquireNamed(name) is { } released)
                {
                    return new InstanceLockResult(released, false);
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
        }

        return new InstanceLockResult(null, false);
    }

    public void OnShowRequested(Action<Action> show)
    {
        ArgumentNullException.ThrowIfNull(show);

        _registration = ThreadPool.RegisterWaitForSingleObject(
            _showRequested,
            (_, _) => show(ConfirmShown),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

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

    private static InstanceLock? TryAcquireNamed(string name)
    {
        try
        {
            var mutex = new Mutex(false, name, out var isFirst);
            if (isFirst)
            {
                return new InstanceLock(mutex, name);
            }

            mutex.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static EventWaitHandle CreateShowRequested(string name) => new(false, EventResetMode.AutoReset, $"{name}.Show");

    private static EventWaitHandle CreateShown(string name) => new(false, EventResetMode.AutoReset, $"{name}.Shown");

    private static string NameOf(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDirectory)).ToUpperInvariant();
        return $"MooltyMedia.Cinelo.{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))}";
    }
}

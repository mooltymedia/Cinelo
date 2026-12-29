using System.Collections.Concurrent;

namespace MooltyMovie.Server;

public sealed class ChangeSignal
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _waiters = new(StringComparer.Ordinal);

    public Task Subscribe(string key) =>
        _waiters.GetOrAdd(key, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

    public void Notify(string key)
    {
        if (_waiters.TryRemove(key, out var source))
        {
            source.TrySetResult();
        }
    }

    public void Forget(string key) => _waiters.TryRemove(key, out _);

    public static async Task WaitAsync(Task subscription, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        try
        {
            await subscription.WaitAsync(timeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            return;
        }
    }
}

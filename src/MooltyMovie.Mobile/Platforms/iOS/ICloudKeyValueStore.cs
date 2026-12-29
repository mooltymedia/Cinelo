using Foundation;
using MooltyMovie.Core.Cloud;

namespace MooltyMovie.Services;

public sealed class ICloudKeyValueStore : ICloudStore, IDisposable
{
    private readonly NSUbiquitousKeyValueStore _store = NSUbiquitousKeyValueStore.DefaultStore;
    private readonly NSObject _observer;

    public ICloudKeyValueStore()
    {
        _observer = NSUbiquitousKeyValueStore.Notifications.ObserveDidChangeExternally(OnChanged);
        _store.Synchronize();
    }

    public event EventHandler? Changed;

    public bool IsSupported => _store.ToDictionary() is not null;

    public bool IsFull { get; private set; }

    public IReadOnlyList<string> Keys => [.. (_store.ToDictionary()?.Keys ?? []).Select(key => key.ToString()).OfType<string>()];

    public byte[]? Read(string key) => _store.GetData(key)?.ToArray();

    public void Write(string key, byte[] content)
    {
        IsFull = false;
        using var data = NSData.FromArray(content);
        _store.SetData(key, data);
        _store.Synchronize();
    }

    public void Remove(string key)
    {
        _store.Remove(key);
        _store.Synchronize();
    }

    public void Dispose() => _observer.Dispose();

    private void OnChanged(object? sender, NSUbiquitousKeyValueStoreChangeEventArgs e)
    {
        if (e.ChangeReason == NSUbiquitousKeyValueStoreChangeReason.QuotaViolationChange)
        {
            IsFull = true;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}

using Cinelo.Core.Backup;

namespace Cinelo.Services;

public sealed class NoCloudStore : ICloudStore
{
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public bool IsSupported => false;

    public bool IsFull => false;

    public IReadOnlyList<string> Keys => [];

    public byte[]? Read(string key) => null;

    public void Write(string key, byte[] content)
    {
    }

    public void Remove(string key)
    {
    }
}

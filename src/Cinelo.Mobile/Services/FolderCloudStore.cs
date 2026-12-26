#if DEBUG
using Cinelo.Core.Backup;

namespace Cinelo.Services;

public sealed class FolderCloudStore : ICloudStore
{
    public const string Variable = "Cinelo__CloudDirectory";

    private readonly string _directory;

    public FolderCloudStore(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
    }

    public event EventHandler? Changed;

    public bool IsSupported => true;

    public bool IsFull => false;

    public IReadOnlyList<string> Keys => Directory.EnumerateFiles(_directory).Select(path => Path.GetFileName(path)).ToArray();

    public byte[]? Read(string key)
    {
        var path = Path.Combine(_directory, key);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    public void Write(string key, byte[] content)
    {
        File.WriteAllBytes(Path.Combine(_directory, key), content);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Remove(string key) => File.Delete(Path.Combine(_directory, key));
}
#endif

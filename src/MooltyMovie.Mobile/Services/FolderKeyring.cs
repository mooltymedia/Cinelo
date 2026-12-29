#if DEBUG
using MooltyMovie.Core.Cloud;

namespace MooltyMovie.Services;

public sealed class FolderKeyring(string directory) : IBackupKeyring
{
    public byte[]? Read(string id) => File.Exists(GetPath(id)) ? File.ReadAllBytes(GetPath(id)) : null;

    public void Write(string id, byte[] key)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(GetPath(id), key);
    }

    public void Clear()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private string GetPath(string id) => Path.Combine(directory, $"{id}.key");
}
#endif

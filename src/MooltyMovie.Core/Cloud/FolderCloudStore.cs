namespace MooltyMovie.Core.Cloud;

public sealed class FolderCloudStore(string directory) : ICloudStore
{
    public const string Extension = ".mooltymovie-backup";

    public event EventHandler? Changed;

    public bool IsSupported => true;

    public bool IsFull => false;

    public IReadOnlyList<string> Keys => Directory.Exists(directory)
        ? [.. Directory.EnumerateFiles(directory, $"*{Extension}").Select(path => Path.GetFileNameWithoutExtension(path))]
        : [];

    public byte[]? Read(string key)
    {
        var path = GetPath(key);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    public void Write(string key, byte[] content)
    {
        Directory.CreateDirectory(directory);
        var path = GetPath(key);
        var temporaryPath = $"{path}.tmp";
        File.WriteAllBytes(temporaryPath, content);
        File.Move(temporaryPath, path, overwrite: true);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Remove(string key) => File.Delete(GetPath(key));

    private string GetPath(string key) => Path.Combine(directory, key + Extension);
}

namespace MooltyMovie.Core.Cloud;

public interface ICloudStore
{
    event EventHandler? Changed;

    bool IsSupported { get; }

    bool IsFull { get; }

    IReadOnlyList<string> Keys { get; }

    byte[]? Read(string key);

    void Write(string key, byte[] content);

    void Remove(string key);
}

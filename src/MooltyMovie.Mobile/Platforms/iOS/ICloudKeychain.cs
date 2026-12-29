using Foundation;
using MooltyMovie.Core.Cloud;
using Security;

namespace MooltyMovie.Services;

public sealed class ICloudKeychain : IBackupKeyring
{
    private const string Service = "com.mooltymedia.cinelo.backup";

    public byte[]? Read(string id)
    {
        using var query = CreateQuery(id);
        using var data = SecKeyChain.QueryAsData(query, false, out var status);
        return status switch
        {
            SecStatusCode.Success => data?.ToArray(),
            SecStatusCode.ItemNotFound => null,
            _ => throw new InvalidOperationException($"The keychain cannot be read: {status}."),
        };
    }

    public void Write(string id, byte[] key)
    {
        using var data = NSData.FromArray(key);
        using var record = CreateQuery(id);
        record.Accessible = SecAccessible.AfterFirstUnlock;
        record.ValueData = data;
        var status = SecKeyChain.Add(record);
        if (status != SecStatusCode.Success)
        {
            throw new InvalidOperationException($"The keychain cannot be written: {status}.");
        }
    }

    public void Clear()
    {
        using var query = CreateQuery(null);
        var status = SecKeyChain.Remove(query);
        if (status is not (SecStatusCode.Success or SecStatusCode.ItemNotFound))
        {
            throw new InvalidOperationException($"The keychain cannot be cleared: {status}.");
        }
    }

    private static SecRecord CreateQuery(string? id)
    {
        var record = new SecRecord(SecKind.GenericPassword) { Service = Service, Synchronizable = true };
        if (id is not null)
        {
            record.Account = id;
        }

        return record;
    }
}

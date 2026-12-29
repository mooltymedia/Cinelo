using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace MooltyMovie.Core.Sync;

public static class SyncCrypto
{
    public const int KeySize = 32;

    private const byte FormatVersion = 2;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public static byte[] NewKey() => RandomNumberGenerator.GetBytes(KeySize);

    public static string NewId() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    public static string AccessToken(ReadOnlySpan<byte> groupKey) => Base64Url.EncodeToString(Derive(groupKey, "cinelo/access/v1"));

    public static string AccessHash(string accessToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(accessToken);

        return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(accessToken)));
    }

    public static byte[] DataKey(ReadOnlySpan<byte> groupKey) => Derive(groupKey, "cinelo/data/v1");

    public static byte[] Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
    {
        var output = new byte[1 + NonceSize + plaintext.Length + TagSize];
        output[0] = FormatVersion;

        var nonce = output.AsSpan(1, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(
            nonce,
            plaintext,
            output.AsSpan(1 + NonceSize, plaintext.Length),
            output.AsSpan(1 + NonceSize + plaintext.Length, TagSize),
            associatedData);

        return output;
    }

    public static byte[]? Decrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> payload, ReadOnlySpan<byte> associatedData)
    {
        if (key.Length != KeySize || payload.Length < 1 + NonceSize + TagSize || payload[0] != FormatVersion)
        {
            return null;
        }

        var length = payload.Length - 1 - NonceSize - TagSize;
        var plaintext = new byte[length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(payload.Slice(1, NonceSize), payload.Slice(1 + NonceSize, length), payload[^TagSize..], plaintext, associatedData);
            return plaintext;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    internal static byte[] Derive(ReadOnlySpan<byte> key, string purpose, ReadOnlySpan<byte> salt = default)
    {
        var output = new byte[KeySize];
        HKDF.DeriveKey(HashAlgorithmName.SHA256, key, output, salt, Encoding.UTF8.GetBytes(purpose));
        return output;
    }
}

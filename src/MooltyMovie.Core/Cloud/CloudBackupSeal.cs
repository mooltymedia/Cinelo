using System.Security.Cryptography;

namespace MooltyMovie.Core.Cloud;

internal static class CloudBackupSeal
{
    public const int Overhead = HeaderSize;

    private const int KeyIdSize = 16;
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int SignatureSize = 8;
    private const int PublicSize = SignatureSize + KeyIdSize;
    private const int HeaderSize = PublicSize + NonceSize + TagSize;

    private static ReadOnlySpan<byte> Signature => "CINELO02"u8;

    public static string CreateKeyId() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(KeyIdSize));

    public static byte[] CreateKey() => RandomNumberGenerator.GetBytes(KeySize);

    public static bool IsSealed(byte[]? content) =>
        content is not null && content.Length > HeaderSize && content.AsSpan(0, SignatureSize).SequenceEqual(Signature);

    public static string ReadKeyId(byte[] content) => Convert.ToHexStringLower(content.AsSpan(SignatureSize, KeyIdSize));

    public static byte[] Seal(byte[] content, string keyId, byte[] key)
    {
        var output = new byte[HeaderSize + content.Length];
        Signature.CopyTo(output);
        Convert.FromHexString(keyId).CopyTo(output, SignatureSize);
        RandomNumberGenerator.Fill(output.AsSpan(PublicSize, NonceSize));

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(
            output.AsSpan(PublicSize, NonceSize),
            content,
            output.AsSpan(HeaderSize),
            output.AsSpan(PublicSize + NonceSize, TagSize),
            output.AsSpan(0, PublicSize));
        return output;
    }

    public static byte[]? Open(byte[] content, byte[] key)
    {
        if (key.Length != KeySize)
        {
            return null;
        }

        var output = new byte[content.Length - HeaderSize];
        using var aes = new AesGcm(key, TagSize);
        try
        {
            aes.Decrypt(
                content.AsSpan(PublicSize, NonceSize),
                content.AsSpan(HeaderSize),
                content.AsSpan(PublicSize + NonceSize, TagSize),
                output,
                content.AsSpan(0, PublicSize));
            return output;
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
    }
}

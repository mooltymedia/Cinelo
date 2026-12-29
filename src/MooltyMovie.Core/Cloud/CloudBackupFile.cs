using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;

namespace MooltyMovie.Core.Cloud;

internal static class CloudBackupFile
{
    private const int PrefixLength = 12;

    private static ReadOnlySpan<byte> Signature => "CINELO01"u8;

    public static byte[] Pack(CloudBackupInfo info, byte[] database)
    {
        var header = JsonSerializer.SerializeToUtf8Bytes(info, CloudBackupJsonContext.Default.CloudBackupInfo);
        using var output = new MemoryStream();
        output.Write(Signature);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, header.Length);
        output.Write(length);
        output.Write(header);
        using (var compressor = new BrotliStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            compressor.Write(database);
        }

        return output.ToArray();
    }

    public static CloudBackupInfo? ReadInfo(byte[]? content)
    {
        if (!TryGetHeader(content, out var headerLength))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(content.AsSpan(PrefixLength, headerLength), CloudBackupJsonContext.Default.CloudBackupInfo);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static void Unpack(byte[] content, Stream database)
    {
        if (!TryGetHeader(content, out var headerLength))
        {
            throw new InvalidDataException("The backup cannot be read.");
        }

        using var input = new MemoryStream(content, PrefixLength + headerLength, content.Length - PrefixLength - headerLength);
        using var decompressor = new BrotliStream(input, CompressionMode.Decompress);
        decompressor.CopyTo(database);
    }

    private static bool TryGetHeader(byte[]? content, out int headerLength)
    {
        headerLength = 0;
        if (content is null || content.Length < PrefixLength || !content.AsSpan(0, Signature.Length).SequenceEqual(Signature))
        {
            return false;
        }

        headerLength = BinaryPrimitives.ReadInt32LittleEndian(content.AsSpan(Signature.Length, 4));
        return headerLength > 0 && headerLength <= content.Length - PrefixLength;
    }
}

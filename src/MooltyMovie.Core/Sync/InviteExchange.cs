using System.Security.Cryptography;
using System.Text;

namespace MooltyMovie.Core.Sync;

public sealed class InviteExchange : IDisposable
{
    private readonly ECDiffieHellman _keys = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

    public byte[] PublicKey => _keys.ExportSubjectPublicKeyInfo();

    public byte[]? DeriveKey(ReadOnlySpan<byte> otherPublicKey, string code)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);

        try
        {
            using var other = ECDiffieHellman.Create();
            other.ImportSubjectPublicKeyInfo(otherPublicKey, out _);

            var shared = _keys.DeriveKeyFromHash(other.PublicKey, HashAlgorithmName.SHA256);
            return SyncCrypto.Derive(shared, "cinelo/invite/v1", Encoding.UTF8.GetBytes(code));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public void Dispose() => _keys.Dispose();
}

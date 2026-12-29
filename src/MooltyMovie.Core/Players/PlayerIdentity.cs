using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace MooltyMovie.Core.Players;

public sealed record PlayerIdentity(string Id, string Secret)
{
    private const int IdBytes = 16;

    public static PlayerIdentity ForProfile(string profileSyncId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileSyncId);

        return new PlayerIdentity(
            Convert.ToHexStringLower(Hash("id", profileSyncId).AsSpan(0, IdBytes)),
            Base64Url.EncodeToString(Hash("secret", profileSyncId)));
    }

    private static byte[] Hash(string purpose, string profileSyncId) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"MooltyMovie player {purpose}|{profileSyncId}"));
}

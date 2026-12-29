namespace MooltyMovie.Core.Players;

public enum PlayersSendResult
{
    Done,
    Withdrawn,
    Failed,
}

public sealed record PlayersDownload(byte[] Content, string? Tag);

public interface IPlayersServer
{
    Task<PlayersDownload?> ReadRankingAsync(string? knownTag, CancellationToken cancellationToken = default);

    Task<PlayersSendResult> SaveAsync(PlayerIdentity player, long acceptedAt, IReadOnlyList<PlayerScore> movies, CancellationToken cancellationToken = default);

    Task<PlayersSendResult> WithdrawAsync(PlayerIdentity player, long withdrawnAt, CancellationToken cancellationToken = default);
}

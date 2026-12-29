namespace MooltyMovie.Core.Sync;

public enum SyncFailure
{
    Offline,
    Refused,
    NotFound,
    Conflict,
    Busy,
    Full,
    Unexpected,
}

public sealed class SyncServerException : Exception
{
    public SyncServerException()
    {
    }

    public SyncServerException(string message)
        : base(message)
    {
    }

    public SyncServerException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public SyncServerException(SyncFailure failure, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Failure = failure;
    }

    public SyncFailure Failure { get; } = SyncFailure.Unexpected;
}

public sealed record SyncPage(IReadOnlyList<byte[]> Payloads, long Cursor, bool HasMore);

public interface ISyncServer
{
    Task CreateGroupAsync(string groupId, string accessHash, CancellationToken cancellationToken = default);

    Task DeleteGroupAsync(string groupId, string accessToken, CancellationToken cancellationToken = default);

    Task PushAsync(string groupId, string accessToken, string deviceId, IReadOnlyList<byte[]> payloads, CancellationToken cancellationToken = default);

    Task<SyncPage> PullAsync(string groupId, string accessToken, string deviceId, long after, int waitSeconds, CancellationToken cancellationToken = default);

    Task<TimeSpan> CreateInviteAsync(string groupId, string accessToken, string codeHash, byte[] publicKey, CancellationToken cancellationToken = default);

    Task<byte[]?> WaitForGuestAsync(string groupId, string accessToken, string codeHash, int waitSeconds, CancellationToken cancellationToken = default);

    Task AnswerInviteAsync(string groupId, string accessToken, string codeHash, byte[] answer, CancellationToken cancellationToken = default);

    Task<byte[]?> JoinInviteAsync(string codeHash, byte[] publicKey, CancellationToken cancellationToken = default);

    Task<byte[]?> WaitForAnswerAsync(string codeHash, int waitSeconds, CancellationToken cancellationToken = default);
}

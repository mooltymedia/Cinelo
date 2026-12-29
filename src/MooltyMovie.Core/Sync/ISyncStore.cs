namespace MooltyMovie.Core.Sync;

public interface ISyncStore
{
    Task<SyncState> GetStateAsync(CancellationToken cancellationToken = default);

    Task IdentifyDeviceAsync(string location, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LocalProfile>> ReadLocalProfilesAsync(CancellationToken cancellationToken = default);

    Task BackUpAsync(string backupsDirectory, CancellationToken cancellationToken = default);

    Task StartAsync(string groupId, byte[] groupKey, CancellationToken cancellationToken = default);

    Task<bool> RestartAsync(string groupId, CancellationToken cancellationToken = default);

    Task JoinAsync(GroupJoin group, IReadOnlyDictionary<long, string> sharedProfileIds, CancellationToken cancellationToken = default);

    Task LeaveAsync(CancellationToken cancellationToken = default);

    Task<int> CountPendingAsync(CancellationToken cancellationToken = default);

    Task<OutboxBatch> ReadOutboxAsync(int limit, CancellationToken cancellationToken = default);

    Task AcknowledgeAsync(long lastSeq, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<long>> ApplyAsync(string groupId, IReadOnlyList<SyncRecord> records, long cursor, CancellationToken cancellationToken = default);

    Task SaveCursorProofAsync(string groupId, long cursor, byte[] proof, CancellationToken cancellationToken = default);
}

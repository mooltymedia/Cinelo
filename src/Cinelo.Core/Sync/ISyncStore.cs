namespace Cinelo.Core.Sync;

public interface ISyncStore
{
    Task<IReadOnlyList<SyncRecord>> ReadAllAsync(CancellationToken cancellationToken = default);

    Task<SyncMergeResult> MergeAsync(IReadOnlyList<SyncRecord> records, CancellationToken cancellationToken = default);

    Task JoinProfileAsync(long profileId, string sharedProfileId, CancellationToken cancellationToken = default);
}

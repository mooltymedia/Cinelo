namespace MooltyMovie.Core.Sync;

public sealed record SyncMergeResult(
    IReadOnlyList<long> ChangedProfileIds,
    IReadOnlyList<SyncRecord> Deferred,
    IReadOnlyList<SyncRecord> ToSend);

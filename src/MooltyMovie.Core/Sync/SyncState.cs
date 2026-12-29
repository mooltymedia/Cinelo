namespace MooltyMovie.Core.Sync;

public sealed record SyncState(
    string DeviceId,
    string? GroupId = null,
    byte[]? GroupKey = null,
    long Cursor = 0,
    byte[]? CursorProof = null,
    DateTimeOffset? LastSyncedAt = null)
{
    public bool IsLinked => GroupId is not null && GroupKey is not null;
}

public sealed record OutboxBatch(long LastSeq, IReadOnlyList<SyncRecord> Records);

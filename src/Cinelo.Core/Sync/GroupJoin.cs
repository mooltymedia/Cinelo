using Cinelo.Core.Profiles;

namespace Cinelo.Core.Sync;

public enum JoinOutcome
{
    Ready,
    UnknownCode,
    NoAnswer,
    Offline,
    Failed,
}

public sealed record SharedProfile(string SyncId, string Name, bool IsChild, int DuelCount);

public sealed record LocalProfile(long Id, string SyncId, string Name, int DuelCount, bool IsUntouched);

public sealed record JoinResult(JoinOutcome Outcome, GroupJoin? Group = null);

public sealed class GroupJoin
{
    private readonly HashSet<string> _deletedProfileIds;

    internal GroupJoin(string groupId, byte[] groupKey, IReadOnlyList<SyncRecord> records, long cursor, IReadOnlyList<LocalProfile> localProfiles)
    {
        GroupId = groupId;
        GroupKey = groupKey;
        Records = records;
        Cursor = cursor;

        _deletedProfileIds = records
            .Where(record => record.Entity == SyncRecord.Profile && record.IsDeleted == true)
            .Select(record => record.Id)
            .ToHashSet(StringComparer.Ordinal);
        SharedProfiles = ReadSharedProfiles();

        var sharedIds = SharedProfiles.Select(profile => profile.SyncId).ToHashSet(StringComparer.Ordinal);
        ProfilesToPlace = [.. localProfiles.Where(profile => !profile.IsUntouched && !sharedIds.Contains(profile.SyncId))];
        AvailableProfiles = [.. SharedProfiles.Where(shared => localProfiles.All(profile => profile.SyncId != shared.SyncId))];
    }

    public IReadOnlyList<SharedProfile> SharedProfiles { get; }

    public IReadOnlyList<SharedProfile> AvailableProfiles { get; }

    public IReadOnlyList<LocalProfile> ProfilesToPlace { get; }

    internal string GroupId { get; }

    internal byte[] GroupKey { get; }

    internal IReadOnlyList<SyncRecord> Records { get; }

    internal long Cursor { get; }

    internal bool IsDeleted(string profileSyncId) => _deletedProfileIds.Contains(profileSyncId);

    private List<SharedProfile> ReadSharedProfiles()
    {
        var valid = Records.Where(record => record.IsValid).ToList();
        var cancelled = valid
            .Where(record => record.Entity == SyncRecord.Duel && record.IsDeleted == true)
            .Select(record => record.Id)
            .ToHashSet(StringComparer.Ordinal);
        var duels = valid
            .Where(record => record.Entity == SyncRecord.Duel && record.IsDeleted != true && record.WinnerMovieId is not null && !cancelled.Contains(record.Id))
            .DistinctBy(record => record.Id)
            .ToLookup(record => record.ProfileId, StringComparer.Ordinal);

        return [.. valid
            .Where(record => record.Entity == SyncRecord.Profile && record.IsDeleted != true && !_deletedProfileIds.Contains(record.Id))
            .GroupBy(record => record.Id, StringComparer.Ordinal)
            .Select(versions =>
            {
                var latest = versions.MaxBy(record => record.UpdatedAt)!;
                var resetPosition = versions.Max(record => record.ResetPosition ?? 0);
                return new SharedProfile(
                    latest.Id,
                    latest.Name!.Trim(),
                    latest.Kind == ProfileKindCodes.Child,
                    duels[latest.Id].Count(duel => duel.Position > resetPosition));
            })];
    }
}

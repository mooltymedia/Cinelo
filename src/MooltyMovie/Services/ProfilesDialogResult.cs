namespace MooltyMovie.Services;

public readonly record struct ProfilesDialogResult(bool HasChanges, IReadOnlySet<long> ChangedRankingIds);

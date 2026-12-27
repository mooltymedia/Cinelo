namespace Cinelo.Services;

public readonly record struct ProfilesDialogResult(bool HasChanges, long? ImportedProfileId, IReadOnlySet<long> ResetProfileIds);

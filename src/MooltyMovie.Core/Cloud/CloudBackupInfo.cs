namespace MooltyMovie.Core.Cloud;

public sealed record CloudBackupInfo(DateTimeOffset SavedAt, int SchemaVersion, int ProfileCount, int DuelCount, string Fingerprint);

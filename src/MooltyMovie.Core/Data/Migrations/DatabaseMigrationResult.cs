namespace MooltyMovie.Core.Data.Migrations;

public sealed record DatabaseMigrationResult(int PreviousVersion, int CurrentVersion, string? BackupPath)
{
    public bool WasCreated => PreviousVersion == 0 && CurrentVersion > 0;

    public bool WasUpgraded => PreviousVersion > 0 && CurrentVersion > PreviousVersion;
}

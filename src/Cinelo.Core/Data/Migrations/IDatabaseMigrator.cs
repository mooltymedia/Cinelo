namespace Cinelo.Core.Data.Migrations;

public interface IDatabaseMigrator
{
    int LatestVersion { get; }

    Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default);
}

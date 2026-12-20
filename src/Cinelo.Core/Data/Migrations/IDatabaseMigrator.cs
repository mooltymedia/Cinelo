namespace Cinelo.Core.Data.Migrations;

public interface IDatabaseMigrator
{
    Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default);
}

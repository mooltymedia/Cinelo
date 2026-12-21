using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Cinelo.Core.Data.Migrations;

public sealed class DatabaseMigrator : IDatabaseMigrator
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly string _backupsDirectory;
    private readonly TimeProvider _timeProvider;
    private readonly IReadOnlyList<DatabaseMigration> _migrations;

    public DatabaseMigrator(ISqliteConnectionFactory connectionFactory, string backupsDirectory, TimeProvider timeProvider)
        : this(connectionFactory, backupsDirectory, timeProvider, DatabaseMigration.LoadEmbedded())
    {
    }

    internal DatabaseMigrator(
        ISqliteConnectionFactory connectionFactory,
        string backupsDirectory,
        TimeProvider timeProvider,
        IReadOnlyList<DatabaseMigration> migrations)
    {
        _connectionFactory = connectionFactory;
        _backupsDirectory = backupsDirectory;
        _timeProvider = timeProvider;
        _migrations = [.. migrations.OrderBy(migration => migration.Version)];
    }

    public int LatestVersion => _migrations.Count == 0 ? 0 : _migrations[^1].Version;

    public async Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var previousVersion = await GetUserVersionAsync(connection, cancellationToken);

        if (previousVersion > LatestVersion)
        {
            throw new InvalidOperationException(
                $"The database version ({previousVersion}) is newer than this version of Cinelo supports ({LatestVersion}).");
        }

        if (previousVersion == LatestVersion)
        {
            return new DatabaseMigrationResult(previousVersion, previousVersion, null);
        }

        var backupPath = previousVersion > 0 ? CreateBackup(connection, previousVersion) : null;

        await ExecuteNonQueryAsync(connection, "PRAGMA journal_mode = WAL;", null, cancellationToken);
        await ExecuteNonQueryAsync(connection, "PRAGMA foreign_keys = OFF;", null, cancellationToken);

        try
        {
            foreach (var migration in _migrations.Where(migration => migration.Version > previousVersion))
            {
                await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

                await ExecuteNonQueryAsync(connection, migration.Sql, transaction, cancellationToken);
                await EnsureForeignKeysAreValidAsync(connection, transaction, migration, cancellationToken);
                await ExecuteNonQueryAsync(
                    connection,
                    string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {migration.Version};"),
                    transaction,
                    cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
        }
        finally
        {
            await ExecuteNonQueryAsync(connection, "PRAGMA foreign_keys = ON;", null, CancellationToken.None);
        }

        return new DatabaseMigrationResult(previousVersion, LatestVersion, backupPath);
    }

    private string CreateBackup(SqliteConnection connection, int version)
    {
        Directory.CreateDirectory(_backupsDirectory);

        var timestamp = _timeProvider.GetLocalNow().ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        var backupPath = Path.Combine(_backupsDirectory, $"cinelo-v{version}-{timestamp}.db");

        using var backupConnection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());
        backupConnection.Open();
        connection.BackupDatabase(backupConnection);

        return backupPath;
    }

    private static async Task<int> GetUserVersionAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    private static async Task EnsureForeignKeysAreValidAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        DatabaseMigration migration,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_key_check;";
        command.Transaction = transaction;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                $"Migration {migration.Version} ({migration.Name}) would leave invalid references in table '{reader.GetString(0)}'.");
        }
    }

    private static async Task ExecuteNonQueryAsync(
        SqliteConnection connection,
        string sql,
        SqliteTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

using Microsoft.Data.Sqlite;

namespace MooltyMovie.Core.Data;

public sealed class SqliteConnectionFactory(string databasePath) : ISqliteConnectionFactory
{
    static SqliteConnectionFactory()
    {
        DapperConfiguration.EnsureConfigured();
    }

    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        ForeignKeys = true,
    }.ToString();

    public async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}

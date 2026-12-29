using Microsoft.Data.Sqlite;
using MooltyMovie.Core.Data;

namespace MooltyMovie.Tests.Data;

internal sealed class TemporaryDatabase : IDisposable
{
    public TemporaryDatabase()
    {
        Directory = Path.Combine(Path.GetTempPath(), "mooltymovie-tests", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
        DatabasePath = Path.Combine(Directory, "mooltymovie.db");
        BackupsDirectory = Path.Combine(Directory, "backups");
        ConnectionFactory = new SqliteConnectionFactory(DatabasePath);
    }

    public string Directory { get; }

    public string DatabasePath { get; }

    public string BackupsDirectory { get; }

    public SqliteConnectionFactory ConnectionFactory { get; }

    public async Task<long> ExecuteScalarAsync(string sql)
    {
        await using var connection = await ConnectionFactory.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    public async Task<List<string>> QueryStringsAsync(string sql)
    {
        await using var connection = await ConnectionFactory.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();

        var values = new List<string>();
        while (await reader.ReadAsync())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = await ConnectionFactory.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        System.IO.Directory.Delete(Directory, recursive: true);
    }
}

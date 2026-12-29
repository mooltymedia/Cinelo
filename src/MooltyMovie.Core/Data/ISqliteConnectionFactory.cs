using Microsoft.Data.Sqlite;

namespace MooltyMovie.Core.Data;

public interface ISqliteConnectionFactory
{
    Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}

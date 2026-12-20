using Microsoft.Data.Sqlite;

namespace Cinelo.Core.Data;

public interface ISqliteConnectionFactory
{
    Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}

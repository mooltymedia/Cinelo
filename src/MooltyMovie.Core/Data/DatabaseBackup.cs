using System.Globalization;
using Microsoft.Data.Sqlite;

namespace MooltyMovie.Core.Data;

internal static class DatabaseBackup
{
    public static string Create(SqliteConnection connection, string backupsDirectory, string label, TimeProvider timeProvider)
    {
        Directory.CreateDirectory(backupsDirectory);

        var timestamp = timeProvider.GetLocalNow().ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        var backupPath = Path.Combine(backupsDirectory, $"mooltymovie-{label}-{timestamp}.db");

        using var backupConnection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());
        backupConnection.Open();
        connection.BackupDatabase(backupConnection);

        return backupPath;
    }
}

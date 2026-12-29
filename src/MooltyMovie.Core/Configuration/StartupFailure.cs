using Microsoft.Data.Sqlite;
using MooltyMovie.Core.Localization;

namespace MooltyMovie.Core.Configuration;

public static class StartupFailure
{
    private const int SqliteReadOnly = 8;
    private const int SqliteCannotOpen = 14;

    public static string MissingFiles => Strings.Startup_MissingFiles;

    public static string Describe(Exception exception, string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return IsWriteFailure(exception)
            ? TextFormat.Fill(Strings.Startup_CannotWrite, dataDirectory)
            : TextFormat.Fill(Strings.Startup_Failed, exception.Message);
    }

    private static bool IsWriteFailure(Exception exception) =>
        exception is UnauthorizedAccessException or SqliteException { SqliteErrorCode: SqliteReadOnly or SqliteCannotOpen };
}

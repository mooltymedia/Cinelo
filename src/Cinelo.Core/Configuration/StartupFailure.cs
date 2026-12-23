using Microsoft.Data.Sqlite;

namespace Cinelo.Core.Configuration;

public static class StartupFailure
{
    private const int SqliteReadOnly = 8;
    private const int SqliteCannotOpen = 14;

    public static string MissingFiles =>
        """
        Il manque des fichiers à Cinelo.

        Tu l'as sans doute lancé depuis le zip. Décompresse d'abord le zip : clic droit dessus, puis "Extraire tout...". Lance ensuite Cinelo.exe dans le dossier obtenu.
        """;

    public static string Describe(Exception exception, string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return IsWriteFailure(exception)
            ? $"""
              Cinelo n'a pas le droit d'écrire dans son dossier :
              {dataDirectory}

              Déplace le dossier de Cinelo ailleurs, par exemple dans tes Documents, puis relance-le.
              """
            : $"""
              Cinelo n'a pas pu démarrer.

              {exception.Message}
              """;
    }

    private static bool IsWriteFailure(Exception exception) =>
        exception is UnauthorizedAccessException or SqliteException { SqliteErrorCode: SqliteReadOnly or SqliteCannotOpen };
}

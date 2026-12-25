namespace Cinelo.Core.Exchange;

public static class ImportedMovieIds
{
    private const string Prefix = "import:";

    public static string Create() => $"{Prefix}{Guid.NewGuid():N}";

    public static bool IsImported(string? id) => id?.StartsWith(Prefix, StringComparison.Ordinal) == true;
}

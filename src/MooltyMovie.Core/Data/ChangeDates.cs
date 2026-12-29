namespace MooltyMovie.Core.Data;

internal static class ChangeDates
{
    public static string Next(string column) =>
        $"CASE WHEN {column} IS NULL OR @Timestamp > {column} THEN @Timestamp ELSE strftime('%Y-%m-%dT%H:%M:%SZ', {column}, '+1 second') END";
}

namespace Cinelo.Core.Configuration;

public sealed class CineloPaths
{
    public const string DatabaseFileName = "cinelo.db";

    public CineloPaths(string dataDirectory, string? postersDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        DataDirectory = Path.GetFullPath(dataDirectory);
        DatabasePath = Path.Combine(DataDirectory, DatabaseFileName);
        BackupsDirectory = Path.Combine(DataDirectory, "backups");
        PostersDirectory = postersDirectory is null ? Path.Combine(DataDirectory, "posters") : Path.GetFullPath(postersDirectory);
        LogsDirectory = Path.Combine(DataDirectory, "logs");
    }

    public string DataDirectory { get; }

    public string DatabasePath { get; }

    public string BackupsDirectory { get; }

    public string PostersDirectory { get; }

    public string LogsDirectory { get; }

    public static CineloPaths FromSettings(CineloSettings settings, string applicationDirectory)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var dataDirectory = string.IsNullOrWhiteSpace(settings.DataDirectory)
            ? applicationDirectory
            : Path.Combine(applicationDirectory, Environment.ExpandEnvironmentVariables(settings.DataDirectory));

        return new CineloPaths(dataDirectory);
    }

    public void EnsureDirectoriesExist()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(PostersDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}

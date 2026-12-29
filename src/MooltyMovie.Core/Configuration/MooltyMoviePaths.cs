namespace MooltyMovie.Core.Configuration;

public sealed class MooltyMoviePaths
{
    public const string DatabaseFileName = "mooltymovie.db";

    public const string LegacyDatabaseFileName = "cinelo.db";

    public MooltyMoviePaths(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        DataDirectory = Path.GetFullPath(dataDirectory);
        DatabasePath = Path.Combine(DataDirectory, DatabaseFileName);
        BackupsDirectory = Path.Combine(DataDirectory, "backups");
        LogsDirectory = Path.Combine(DataDirectory, "logs");
    }

    public string DataDirectory { get; }

    public string DatabasePath { get; }

    public string BackupsDirectory { get; }

    public string LogsDirectory { get; }

    public static MooltyMoviePaths FromSettings(MooltyMovieSettings settings, string applicationDirectory)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var dataDirectory = string.IsNullOrWhiteSpace(settings.DataDirectory)
            ? applicationDirectory
            : Path.Combine(applicationDirectory, Environment.ExpandEnvironmentVariables(settings.DataDirectory));

        return new MooltyMoviePaths(dataDirectory);
    }

    public void EnsureDirectoriesExist()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(LogsDirectory);
        AdoptLegacyDatabase();
    }

    private void AdoptLegacyDatabase()
    {
        var legacyPath = Path.Combine(DataDirectory, LegacyDatabaseFileName);
        if (File.Exists(DatabasePath) || !File.Exists(legacyPath))
        {
            return;
        }

        using (new FileStream(legacyPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
        }

        foreach (var suffix in (string[])["-wal", "-shm", string.Empty])
        {
            if (File.Exists(legacyPath + suffix))
            {
                File.Move(legacyPath + suffix, DatabasePath + suffix, overwrite: true);
            }
        }
    }
}

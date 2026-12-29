namespace MooltyMovie.Core.Configuration;

public sealed class MooltyMovieSettings
{
    public const string SectionName = "MooltyMovie";

    public string Language { get; set; } = string.Empty;

    public string DataDirectory { get; set; } = string.Empty;

    public bool QuickKeyboardChoice { get; set; }

    public bool Animations { get; set; } = true;

    public bool Sounds { get; set; } = true;

    public bool CheckForUpdates { get; set; } = true;

    public string SyncServer { get; set; } = string.Empty;

    public string PlayersServer { get; set; } = string.Empty;

    public string BackupDirectory { get; set; } = string.Empty;
}

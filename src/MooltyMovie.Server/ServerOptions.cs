namespace MooltyMovie.Server;

public sealed class ServerOptions
{
    public const string SectionName = "MooltyMovie";

    public string DataDirectory { get; set; } = "data";

    public bool TrustProxy { get; set; }

    public int InviteMinutes { get; set; } = 15;

    public int InviteCleanupSeconds { get; set; } = 60;

    public int MaxWaitSeconds { get; set; } = 30;

    public int RequestsPerMinute { get; set; } = 300;

    public int JoinsPerMinute { get; set; } = 20;

    public int GroupsPerHour { get; set; } = 20;

    public int MaxPayloadBytes { get; set; } = 8192;

    public int MaxBatch { get; set; } = 500;

    public int PageSize { get; set; } = 500;

    public long MaxGroupBytes { get; set; } = 32 * 1024 * 1024;
}

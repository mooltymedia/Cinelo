namespace MooltyMovie.Server.Players;

public sealed class PlayersOptions
{
    public string DataDirectory { get; set; } = "data";

    public bool TrustProxy { get; set; }

    public int RequestsPerMinute { get; set; } = 120;

    public int NewPlayersPerDay { get; set; } = 30;

    public int MaxBodyBytes { get; set; } = 256 * 1024;

    public int MaxMovies { get; set; } = 3000;

    public int MinPlayerDuels { get; set; } = 30;

    public int MinMoviePlayers { get; set; } = 20;

    public int RankingMinutes { get; set; } = 60;

    public int KeepDays { get; set; } = 730;
}

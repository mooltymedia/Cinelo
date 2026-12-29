namespace MooltyMovie.Server.Players;

public sealed class RankingCalculator
{
    private const double Middle = 0.5;
    private const double PriorWeight = 5;
    private const double HalfConfidenceDuels = 3;
    private const int ScoreDecimals = 5;

    private readonly Dictionary<string, Total> _totals = new(StringComparer.Ordinal);

    private int _players;

    public void Add(IReadOnlyList<PlayerMovie> movies)
    {
        ArgumentNullException.ThrowIfNull(movies);

        if (movies.Count < 2)
        {
            return;
        }

        _players++;
        var sorted = movies.OrderBy(movie => movie.Elo).ToList();
        for (var start = 0; start < sorted.Count;)
        {
            var end = start;
            while (end + 1 < sorted.Count && sorted[end + 1].Elo == sorted[start].Elo)
            {
                end++;
            }

            var position = (start + end) / 2d / (sorted.Count - 1);
            for (var index = start; index <= end; index++)
            {
                Add(sorted[index], position);
            }

            start = end + 1;
        }
    }

    public PlayersRanking Build(int minMoviePlayers, DateTimeOffset now) => new(
        now,
        _players,
        [.. _totals
            .Where(total => total.Value.Players >= minMoviePlayers)
            .Select(total => new RankedMovie(total.Key, Score(total.Value), total.Value.Players))
            .OrderByDescending(movie => movie.Score)
            .ThenBy(movie => movie.Id, StringComparer.Ordinal)]);

    private void Add(PlayerMovie movie, double position)
    {
        var total = _totals.GetValueOrDefault(movie.Id!);
        var weight = movie.Duels / (movie.Duels + HalfConfidenceDuels);
        _totals[movie.Id!] = new Total(total.Sum + (weight * position), total.Weight + weight, total.Players + 1);
    }

    private static double Score(Total total) =>
        Math.Round((total.Sum + (PriorWeight * Middle)) / (total.Weight + PriorWeight), ScoreDecimals);

    private readonly record struct Total(double Sum, double Weight, int Players);
}

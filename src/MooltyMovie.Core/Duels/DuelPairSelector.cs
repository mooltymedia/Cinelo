using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Duels;

public sealed class DuelPairSelector(Random random)
{
    public const int MaxCooldownDuels = 10;

    private const double NewcomerBonus = 3;
    private const double PlacementEloSpread = 400;
    private const double EloSpread = 200;
    private const double MinimumWeight = 1e-9;

    public (long LeftMovieId, long RightMovieId)? SelectPair(
        IReadOnlyList<Movie> movies,
        IReadOnlyList<DuelSummary> historyNewestFirst)
    {
        ArgumentNullException.ThrowIfNull(movies);
        ArgumentNullException.ThrowIfNull(historyNewestFirst);

        var candidates = movies.Where(movie => !movie.IsExcluded).ToList();
        if (candidates.Count < 2)
        {
            return null;
        }

        var statistics = ComputeStatistics(historyNewestFirst);
        var cooldownMovieIds = GetCooldownMovieIds(historyNewestFirst, CooldownDuelCount(candidates.Count));

        var pool = candidates.Where(movie => !cooldownMovieIds.Contains(movie.Id)).ToList();
        if (pool.Count < 2)
        {
            pool = candidates;
        }

        var playedOpponentsByMovie = GetPlayedOpponents(historyNewestFirst);
        var poolIds = pool.Select(movie => movie.Id).ToHashSet();

        var firstPool = pool.Where(movie => HasUnplayedOpponent(movie.Id, poolIds, playedOpponentsByMovie)).ToList();
        if (firstPool.Count == 0)
        {
            firstPool = pool;
        }

        var unplayed = firstPool.Where(movie => movie.DuelCount == 0).ToList();
        if (unplayed.Count > 0)
        {
            firstPool = unplayed;
        }

        var first = PickWeighted(firstPool, movie => FirstWeight(movie, statistics));
        var second = PickOpponent(first, pool, candidates, playedOpponentsByMovie, statistics);

        return random.Next(2) == 0 ? (first.Id, second.Id) : (second.Id, first.Id);
    }

    public long? SelectOpponent(
        IReadOnlyList<Movie> movies,
        IReadOnlyList<DuelSummary> historyNewestFirst,
        long movieId)
    {
        ArgumentNullException.ThrowIfNull(movies);
        ArgumentNullException.ThrowIfNull(historyNewestFirst);

        var candidates = movies.Where(movie => !movie.IsExcluded).ToList();
        var first = candidates.Find(movie => movie.Id == movieId);
        if (first is null || candidates.Count < 2)
        {
            return null;
        }

        var statistics = ComputeStatistics(historyNewestFirst);
        var cooldownMovieIds = GetCooldownMovieIds(historyNewestFirst, CooldownDuelCount(candidates.Count));
        var pool = candidates.Where(movie => movie.Id == movieId || !cooldownMovieIds.Contains(movie.Id)).ToList();
        if (pool.Count < 2)
        {
            pool = candidates;
        }

        return PickOpponent(first, pool, candidates, GetPlayedOpponents(historyNewestFirst), statistics).Id;
    }

    private Movie PickOpponent(
        Movie first,
        List<Movie> pool,
        List<Movie> candidates,
        Dictionary<long, HashSet<long>> playedOpponentsByMovie,
        Dictionary<long, MovieDuelStatistics> statistics)
    {
        var playedOpponents = playedOpponentsByMovie.GetValueOrDefault(first.Id) ?? [];

        var opponents = pool.Where(movie => movie.Id != first.Id && !playedOpponents.Contains(movie.Id)).ToList();
        if (opponents.Count == 0)
        {
            opponents = candidates.Where(movie => movie.Id != first.Id && !playedOpponents.Contains(movie.Id)).ToList();
        }

        if (opponents.Count == 0)
        {
            opponents = pool.Where(movie => movie.Id != first.Id).ToList();
        }

        var spread = first.DuelCount < EloCalculator.PlacementDuelCount ? PlacementEloSpread : EloSpread;
        return PickWeighted(opponents, movie => OpponentWeight(first, movie, spread, statistics));
    }

    internal static int CooldownDuelCount(int candidateCount) =>
        Math.Clamp((candidateCount - 2) / 4, 0, MaxCooldownDuels);

    internal static double FirstWeight(Movie movie, IReadOnlyDictionary<long, MovieDuelStatistics> statistics)
    {
        var stats = statistics.GetValueOrDefault(movie.Id);
        var weight = Math.Pow(1.0 / (1 + stats.Appearances), 1.5) / (1 + stats.Skips);

        return movie.DuelCount < EloCalculator.PlacementDuelCount ? weight * NewcomerBonus : weight;
    }

    internal static double OpponentWeight(
        Movie first,
        Movie opponent,
        double spread,
        IReadOnlyDictionary<long, MovieDuelStatistics> statistics)
    {
        var stats = statistics.GetValueOrDefault(opponent.Id);
        var ratingGap = (opponent.EloRating - first.EloRating) / spread;
        var closeness = Math.Exp(-ratingGap * ratingGap);
        var freshness = Math.Sqrt(1.0 / (1 + stats.Appearances));

        return closeness * freshness / (1 + stats.Skips);
    }

    internal static Dictionary<long, MovieDuelStatistics> ComputeStatistics(IReadOnlyList<DuelSummary> history)
    {
        var statistics = new Dictionary<long, MovieDuelStatistics>();

        foreach (var duel in history)
        {
            Add(duel.LeftMovieId, duel.IsSkipped);
            Add(duel.RightMovieId, duel.IsSkipped);
        }

        return statistics;

        void Add(long movieId, bool isSkipped)
        {
            var current = statistics.GetValueOrDefault(movieId);
            statistics[movieId] = new MovieDuelStatistics(current.Appearances + 1, current.Skips + (isSkipped ? 1 : 0));
        }
    }

    private static Dictionary<long, HashSet<long>> GetPlayedOpponents(IReadOnlyList<DuelSummary> history)
    {
        var playedOpponents = new Dictionary<long, HashSet<long>>();

        foreach (var duel in history)
        {
            Add(duel.LeftMovieId, duel.RightMovieId);
            Add(duel.RightMovieId, duel.LeftMovieId);
        }

        return playedOpponents;

        void Add(long movieId, long opponentId)
        {
            if (!playedOpponents.TryGetValue(movieId, out var opponents))
            {
                opponents = [];
                playedOpponents[movieId] = opponents;
            }

            opponents.Add(opponentId);
        }
    }

    private static bool HasUnplayedOpponent(long movieId, HashSet<long> poolIds, Dictionary<long, HashSet<long>> playedOpponentsByMovie) =>
        !playedOpponentsByMovie.TryGetValue(movieId, out var played)
        || poolIds.Any(id => id != movieId && !played.Contains(id));

    private static HashSet<long> GetCooldownMovieIds(IReadOnlyList<DuelSummary> historyNewestFirst, int cooldownDuels) =>
        historyNewestFirst
            .Take(cooldownDuels)
            .SelectMany(duel => new[] { duel.LeftMovieId, duel.RightMovieId })
            .ToHashSet();

    private Movie PickWeighted(List<Movie> movies, Func<Movie, double> weight)
    {
        var weights = movies.Select(movie => Math.Max(MinimumWeight, weight(movie))).ToArray();
        var target = random.NextDouble() * weights.Sum();

        for (var index = 0; index < movies.Count; index++)
        {
            target -= weights[index];
            if (target <= 0)
            {
                return movies[index];
            }
        }

        return movies[^1];
    }
}

public readonly record struct MovieDuelStatistics(int Appearances, int Skips);

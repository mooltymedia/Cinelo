using MooltyMovie.Core.Duels;
using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Sync;

internal readonly record struct DuelScores(double LeftBefore, double RightBefore, double LeftAfter, double RightAfter);

internal sealed record ReplayDuel(
    string SyncId,
    long Position,
    long LeftMovieId,
    long RightMovieId,
    long? WinnerMovieId,
    DateTimeOffset CreatedAt,
    DuelScores Recorded,
    DuelScores Current);

internal readonly record struct MovieFigures(double EloRating, int DuelCount, int WinCount, DateTimeOffset? LastDuelAt)
{
    public static MovieFigures Initial { get; } = new(Movie.InitialEloRating, 0, 0, null);
}

internal sealed record DuelReplayResult(
    IReadOnlyList<ReplayDuel> Changed,
    IReadOnlyList<ReplayDuel> Duplicates,
    IReadOnlyDictionary<long, MovieFigures> Figures);

internal static class DuelReplay
{
    private const double Tolerance = 1e-6;

    public static DuelReplayResult Run(IEnumerable<ReplayDuel> duels)
    {
        var changed = new List<ReplayDuel>();
        var duplicates = new List<ReplayDuel>();
        var figures = new Dictionary<long, MovieFigures>();
        var seen = new HashSet<(long, long, long?, DateTimeOffset, DuelScores)>();

        foreach (var duel in duels.OrderBy(duel => duel.Position).ThenBy(duel => duel.SyncId, StringComparer.Ordinal))
        {
            if (!seen.Add((duel.LeftMovieId, duel.RightMovieId, duel.WinnerMovieId, duel.CreatedAt, duel.Recorded)))
            {
                duplicates.Add(duel);
                continue;
            }

            var left = figures.GetValueOrDefault(duel.LeftMovieId, MovieFigures.Initial);
            var right = figures.GetValueOrDefault(duel.RightMovieId, MovieFigures.Initial);
            var scores = GetScores(duel, left, right);

            if (scores != duel.Current)
            {
                changed.Add(duel with { Current = scores });
            }

            if (duel.WinnerMovieId is { } winner)
            {
                figures[duel.LeftMovieId] = Advance(left, scores.LeftAfter, winner == duel.LeftMovieId, duel.CreatedAt);
                figures[duel.RightMovieId] = Advance(right, scores.RightAfter, winner == duel.RightMovieId, duel.CreatedAt);
            }
        }

        return new DuelReplayResult(changed, duplicates, figures);
    }

    private static DuelScores GetScores(ReplayDuel duel, MovieFigures left, MovieFigures right)
    {
        if (Math.Abs(left.EloRating - duel.Recorded.LeftBefore) < Tolerance
            && Math.Abs(right.EloRating - duel.Recorded.RightBefore) < Tolerance)
        {
            return duel.Recorded;
        }

        var outcome = duel.WinnerMovieId is not { } winner
            ? DuelOutcome.Skipped
            : winner == duel.LeftMovieId ? DuelOutcome.LeftWins : DuelOutcome.RightWins;
        var (leftAfter, rightAfter) = EloCalculator.Compute(left.EloRating, left.DuelCount, right.EloRating, right.DuelCount, outcome);

        return new DuelScores(left.EloRating, right.EloRating, leftAfter, rightAfter);
    }

    private static MovieFigures Advance(MovieFigures figures, double rating, bool won, DateTimeOffset playedAt) => new(
        rating,
        figures.DuelCount + 1,
        figures.WinCount + (won ? 1 : 0),
        figures.LastDuelAt > playedAt ? figures.LastDuelAt : playedAt);
}

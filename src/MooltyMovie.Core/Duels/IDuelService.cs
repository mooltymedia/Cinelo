using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Ranking;

namespace MooltyMovie.Core.Duels;

public interface IDuelService
{
    Task<DuelPair?> GetNextPairAsync(CancellationToken cancellationToken = default);

    Task<DuelResult> RecordAsync(DuelPair pair, DuelOutcome outcome, CancellationToken cancellationToken = default);

    Task<DuelPair?> UndoLastAsync(CancellationToken cancellationToken = default);

    Task SetExclusionAsync(long movieId, MovieExclusion? exclusion, CancellationToken cancellationToken = default);

    Task<DuelPair?> ReplaceMovieAsync(DuelPair pair, long replacedMovieId, CancellationToken cancellationToken = default);

    Task<DuelPair?> RefreshPairAsync(DuelPair pair, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<long, RankingEntry>> GetRankingAsync(CancellationToken cancellationToken = default);

    Task<int> CountDecidedAsync(CancellationToken cancellationToken = default);
}

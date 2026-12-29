using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Profiles;
using MooltyMovie.Core.Ranking;

namespace MooltyMovie.Core.Duels;

public sealed class DuelService(
    IMovieRepository movieRepository,
    IDuelRepository duelRepository,
    DuelPairSelector pairSelector,
    ProfileContext profileContext,
    TimeProvider timeProvider) : IDuelService
{
    public async Task<DuelPair?> GetNextPairAsync(CancellationToken cancellationToken = default)
    {
        var movies = await movieRepository.GetForProfileAsync(profileContext.Current, cancellationToken);
        var history = await duelRepository.GetHistoryNewestFirstAsync(profileContext.Current.Id, cancellationToken);

        var pair = pairSelector.SelectPair(movies, history);
        if (pair is not { } ids)
        {
            return null;
        }

        var moviesById = movies.ToDictionary(movie => movie.Id);
        return new DuelPair(moviesById[ids.LeftMovieId], moviesById[ids.RightMovieId]);
    }

    public async Task<DuelResult> RecordAsync(DuelPair pair, DuelOutcome outcome, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pair);

        pair = await RefreshPairAsync(pair, cancellationToken) ?? pair;
        var (leftEloAfter, rightEloAfter) = EloCalculator.Compute(
            pair.Left.EloRating,
            pair.Left.DuelCount,
            pair.Right.EloRating,
            pair.Right.DuelCount,
            outcome);

        var winnerMovieId = outcome switch
        {
            DuelOutcome.LeftWins => pair.Left.Id,
            DuelOutcome.RightWins => pair.Right.Id,
            _ => (long?)null,
        };

        await duelRepository.SaveAsync(
            new DuelRecord
            {
                ProfileId = profileContext.Current.Id,
                LeftMovieId = pair.Left.Id,
                RightMovieId = pair.Right.Id,
                WinnerMovieId = winnerMovieId,
                LeftEloBefore = pair.Left.EloRating,
                RightEloBefore = pair.Right.EloRating,
                LeftEloAfter = leftEloAfter,
                RightEloAfter = rightEloAfter,
                CreatedAt = timeProvider.GetUtcNow(),
            },
            cancellationToken);

        return new DuelResult(pair, outcome, leftEloAfter, rightEloAfter);
    }

    public async Task<DuelPair?> UndoLastAsync(CancellationToken cancellationToken = default)
    {
        var undone = await duelRepository.UndoLastAsync(profileContext.Current.Id, cancellationToken);
        if (undone is null)
        {
            return null;
        }

        return await LoadPairAsync(undone.LeftMovieId, undone.RightMovieId, cancellationToken);
    }

    public Task SetExclusionAsync(long movieId, MovieExclusion? exclusion, CancellationToken cancellationToken = default) =>
        movieRepository.SetExclusionAsync(profileContext.Current.Id, movieId, exclusion, timeProvider.GetUtcNow(), cancellationToken);

    public async Task<DuelPair?> ReplaceMovieAsync(DuelPair pair, long replacedMovieId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pair);

        var keptOnLeft = pair.Right.Id == replacedMovieId;
        var keptMovieId = keptOnLeft ? pair.Left.Id : pair.Right.Id;

        var movies = await movieRepository.GetForProfileAsync(profileContext.Current, cancellationToken);
        var history = await duelRepository.GetHistoryNewestFirstAsync(profileContext.Current.Id, cancellationToken);
        var opponentId = pairSelector.SelectOpponent(movies, history, keptMovieId);
        if (opponentId is not { } id)
        {
            return await GetNextPairAsync(cancellationToken);
        }

        var moviesById = movies.ToDictionary(movie => movie.Id);
        return keptOnLeft
            ? new DuelPair(moviesById[keptMovieId], moviesById[id])
            : new DuelPair(moviesById[id], moviesById[keptMovieId]);
    }

    public Task<DuelPair?> RefreshPairAsync(DuelPair pair, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pair);

        return LoadPairAsync(pair.Left.Id, pair.Right.Id, cancellationToken);
    }

    private async Task<DuelPair?> LoadPairAsync(long leftMovieId, long rightMovieId, CancellationToken cancellationToken)
    {
        var movies = (await movieRepository.GetForProfileAsync(profileContext.Current, cancellationToken)).ToDictionary(movie => movie.Id);

        return movies.TryGetValue(leftMovieId, out var left) && movies.TryGetValue(rightMovieId, out var right)
            ? new DuelPair(left, right)
            : null;
    }

    public async Task<IReadOnlyDictionary<long, RankingEntry>> GetRankingAsync(CancellationToken cancellationToken = default) =>
        RankingBuilder.Build(await movieRepository.GetForProfileAsync(profileContext.Current, cancellationToken)).ToDictionary(entry => entry.Movie.Id);

    public Task<int> CountDecidedAsync(CancellationToken cancellationToken = default) =>
        duelRepository.CountDecidedAsync(profileContext.Current.Id, cancellationToken);
}

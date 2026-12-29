namespace MooltyMovie.Core.Duels;

public sealed record DuelSummary(long LeftMovieId, long RightMovieId, long? WinnerMovieId)
{
    public bool IsSkipped => WinnerMovieId is null;

    public bool Involves(long movieId) => LeftMovieId == movieId || RightMovieId == movieId;
}

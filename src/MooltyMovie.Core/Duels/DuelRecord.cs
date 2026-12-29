namespace MooltyMovie.Core.Duels;

public sealed class DuelRecord
{
    public long Id { get; init; }

    public long ProfileId { get; init; }

    public long LeftMovieId { get; init; }

    public long RightMovieId { get; init; }

    public long? WinnerMovieId { get; init; }

    public double LeftEloBefore { get; init; }

    public double RightEloBefore { get; init; }

    public double LeftEloAfter { get; init; }

    public double RightEloAfter { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DuelSummary ToSummary() => new(LeftMovieId, RightMovieId, WinnerMovieId);
}

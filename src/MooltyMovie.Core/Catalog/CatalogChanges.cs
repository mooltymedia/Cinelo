namespace MooltyMovie.Core.Catalog;

public sealed record CatalogChanges(
    IReadOnlyList<CatalogMovie> Saved,
    IReadOnlyList<long> RemovedMovieIds,
    DateTimeOffset Timestamp)
{
    public bool HasChanges => Saved.Count > 0 || RemovedMovieIds.Count > 0;
}

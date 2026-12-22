namespace Cinelo.Core.Catalog;

public sealed record CatalogChanges(
    IReadOnlyList<CatalogMovie> Added,
    IReadOnlyList<CatalogMovieLink> Linked,
    IReadOnlyList<long> RemovedMovieIds,
    DateTimeOffset Timestamp)
{
    public bool HasChanges => Added.Count > 0 || Linked.Count > 0 || RemovedMovieIds.Count > 0;
}

public sealed record CatalogMovieLink(long MovieId, CatalogMovie Movie);

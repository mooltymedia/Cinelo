using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Profiles;

namespace MooltyMovie.Core.Movies;

public interface IMovieRepository
{
    Task<IReadOnlyList<Movie>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Movie>> GetForProfileAsync(Profile profile, CancellationToken cancellationToken = default);

    Task SetExclusionAsync(long profileId, long movieId, MovieExclusion? exclusion, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task SaveCatalogChangesAsync(CatalogChanges changes, CancellationToken cancellationToken = default);
}

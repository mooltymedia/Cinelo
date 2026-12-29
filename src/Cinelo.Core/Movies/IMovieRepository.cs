using Cinelo.Core.Catalog;
using Cinelo.Core.Profiles;

namespace Cinelo.Core.Movies;

public interface IMovieRepository
{
    Task<IReadOnlyList<Movie>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Movie>> GetForProfileAsync(Profile profile, CancellationToken cancellationToken = default);

    Task SetExclusionAsync(long profileId, long movieId, MovieExclusion? exclusion, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task SaveCatalogChangesAsync(CatalogChanges changes, CancellationToken cancellationToken = default);
}

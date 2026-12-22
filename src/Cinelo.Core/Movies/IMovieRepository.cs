using Cinelo.Core.Catalog;
using Cinelo.Core.Profiles;
using Cinelo.Core.Tmdb;

namespace Cinelo.Core.Movies;

public interface IMovieRepository
{
    Task<IReadOnlyList<Movie>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Movie>> GetForProfileAsync(Profile profile, CancellationToken cancellationToken = default);

    Task SetExclusionAsync(long profileId, long movieId, MovieExclusion? exclusion, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task SetForChildrenAsync(long movieId, bool? forChildren, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task SetForArthouseAsync(long movieId, bool? forArthouse, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task<int> CountPresentAsync(CancellationToken cancellationToken = default);

    Task SaveLibraryChangesAsync(MovieLibraryChanges changes, CancellationToken cancellationToken = default);

    Task SaveCatalogChangesAsync(CatalogChanges changes, CancellationToken cancellationToken = default);

    Task SaveMetadataAsync(long movieId, TmdbMovieDetails details, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task SavePosterFileNameAsync(long movieId, string posterFileName, DateTimeOffset timestamp, CancellationToken cancellationToken = default);
}

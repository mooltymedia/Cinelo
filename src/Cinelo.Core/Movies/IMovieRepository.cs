using Cinelo.Core.Tmdb;

namespace Cinelo.Core.Movies;

public interface IMovieRepository
{
    Task<IReadOnlyList<Movie>> GetAllAsync(CancellationToken cancellationToken = default);

    Task SetExclusionAsync(long movieId, MovieExclusion? exclusion, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task<int> CountPresentAsync(CancellationToken cancellationToken = default);

    Task SaveLibraryChangesAsync(MovieLibraryChanges changes, CancellationToken cancellationToken = default);

    Task SaveMetadataAsync(long movieId, TmdbMovieDetails details, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task SavePosterFileNameAsync(long movieId, string posterFileName, DateTimeOffset timestamp, CancellationToken cancellationToken = default);
}

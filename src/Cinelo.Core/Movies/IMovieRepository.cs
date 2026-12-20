namespace Cinelo.Core.Movies;

public interface IMovieRepository
{
    Task<IReadOnlyList<Movie>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<int> CountPresentAsync(CancellationToken cancellationToken = default);

    Task SaveLibraryChangesAsync(MovieLibraryChanges changes, CancellationToken cancellationToken = default);
}

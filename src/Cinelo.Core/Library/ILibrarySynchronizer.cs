namespace Cinelo.Core.Library;

public interface ILibrarySynchronizer
{
    Task<LibrarySynchronizationResult> SynchronizeAsync(string moviesDirectory, CancellationToken cancellationToken = default);
}

namespace Cinelo.Core.Catalog;

public interface ICatalogSynchronizer
{
    Task<bool> SynchronizeAsync(CancellationToken cancellationToken = default);
}

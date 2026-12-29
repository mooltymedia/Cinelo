namespace Cinelo.Core.Catalog;

public interface ICatalogSynchronizer
{
    Task SynchronizeAsync(CancellationToken cancellationToken = default);
}

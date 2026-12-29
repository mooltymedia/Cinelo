namespace MooltyMovie.Core.Catalog;

public interface ICatalogSynchronizer
{
    Task SynchronizeAsync(CancellationToken cancellationToken = default);
}

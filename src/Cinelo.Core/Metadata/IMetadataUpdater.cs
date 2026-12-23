namespace Cinelo.Core.Metadata;

public interface IMetadataUpdater
{
    Task<MetadataUpdateResult> UpdateAsync(IProgress<MetadataProgress>? progress = null, CancellationToken cancellationToken = default);

    Task<int> RefreshExpiredAsync(IProgress<MetadataProgress>? progress = null, CancellationToken cancellationToken = default);
}

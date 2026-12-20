namespace Cinelo.Core.Metadata;

public interface IMetadataUpdater
{
    Task<MetadataUpdateResult> UpdateAsync(IProgress<MetadataProgress>? progress = null, CancellationToken cancellationToken = default);
}

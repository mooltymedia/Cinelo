namespace Cinelo.Core.Metadata;

public sealed record MetadataUpdateResult(
    bool IsTmdbConfigured,
    int MetadataUpdatedCount,
    int PostersSavedCount,
    int NotFoundCount,
    int FailedCount,
    int WithoutPosterCount);

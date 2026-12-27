using Cinelo.Core.Localization;
using Cinelo.Core.Metadata;

namespace Cinelo.ViewModels;

public static class MetadataStatus
{
    public static IEnumerable<string> Describe(MetadataUpdateResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.MetadataUpdatedCount > 0)
        {
            yield return TextFormat.Count(result.MetadataUpdatedCount, Strings.Status_Metadata_One, Strings.Status_Metadata_Other);
        }

        if (result.PostersSavedCount > 0)
        {
            yield return TextFormat.Count(result.PostersSavedCount, Strings.Status_Posters_One, Strings.Status_Posters_Other);
        }

        if (result.NotFoundCount > 0)
        {
            yield return TextFormat.Count(result.NotFoundCount, Strings.Status_NotFound_One, Strings.Status_NotFound_Other);
        }

        if (result.FailedCount > 0)
        {
            yield return TextFormat.Count(result.FailedCount, Strings.Status_Failed_One, Strings.Status_Failed_Other);
        }

        if (result.WithoutPosterCount > 0)
        {
            yield return TextFormat.Count(result.WithoutPosterCount, Strings.Status_WithoutPoster_One, Strings.Status_WithoutPoster_Other);
        }
    }
}

using System.Text.Json;
using Cinelo.Core.Localization;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;

namespace Cinelo.Core.Exchange;

internal static class ProfileFileReader
{
    public static async Task<ProfileFile> ReadAsync(Stream source, CancellationToken cancellationToken)
    {
        ProfileFile? file;
        try
        {
            file = await JsonSerializer.DeserializeAsync(source, ProfileFileJsonContext.Default.ProfileFile, cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new ProfileFileException(Strings.Exchange_InvalidFile, exception);
        }

        if (file is null || file.Format != ProfileFile.FormatName || file.Version < 1)
        {
            throw new ProfileFileException(Strings.Exchange_InvalidFile);
        }

        if (file.Version > ProfileFile.CurrentVersion)
        {
            throw new ProfileFileException(Strings.Exchange_NewerFile);
        }

        return IsValid(file) ? file : throw new ProfileFileException(Strings.Exchange_InvalidFile);
    }

    private static bool IsValid(ProfileFile file) =>
        !string.IsNullOrWhiteSpace(file.Name)
        && file.Kind is (ProfileKindCodes.General or ProfileKindCodes.Child)
        && file.Source is (ProfileSourceCodes.Library or ProfileSourceCodes.Catalog or ProfileSourceCodes.Both)
        && file is { Movies: { } movies, Duels: { } duels }
        && movies.All(IsValid)
        && duels.All(duel => IsValid(duel, movies.Count));

    private static bool IsValid(ProfileFileMovie? movie) =>
        movie is not null
        && !string.IsNullOrWhiteSpace(movie.Title)
        && movie.DuelCount >= 0
        && movie.WinCount >= 0
        && movie.WinCount <= movie.DuelCount
        && movie.ExclusionReason is (null or MovieExclusionCodes.NotSeen or MovieExclusionCodes.NotInterested);

    private static bool IsValid(ProfileFileDuel? duel, int movieCount) =>
        duel is not null
        && duel.Left >= 0
        && duel.Left < movieCount
        && duel.Right >= 0
        && duel.Right < movieCount
        && duel.Left != duel.Right
        && (duel.Winner is null || duel.Winner == duel.Left || duel.Winner == duel.Right);
}

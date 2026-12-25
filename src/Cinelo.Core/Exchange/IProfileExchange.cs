using Cinelo.Core.Profiles;

namespace Cinelo.Core.Exchange;

public interface IProfileExchange
{
    string GetFileName(string profileName);

    Task ExportAsync(long profileId, Stream destination, CancellationToken cancellationToken = default);

    Task<ProfileFile> ReadAsync(Stream source, CancellationToken cancellationToken = default);

    Task<Profile?> FindExistingAsync(ProfileFile file, CancellationToken cancellationToken = default);

    Task<long> ImportAsync(ProfileFile file, ProfileSource? sourceForNewProfile = null, CancellationToken cancellationToken = default);
}

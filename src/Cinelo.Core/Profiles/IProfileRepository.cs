namespace Cinelo.Core.Profiles;

public interface IProfileRepository
{
    Task<IReadOnlyList<Profile>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Profile> AddAsync(string name, bool isChild, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task UpdateAsync(long profileId, string name, bool isChild, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task DeleteAsync(long profileId, CancellationToken cancellationToken = default);

    Task MarkUsedAsync(long profileId, DateTimeOffset timestamp, CancellationToken cancellationToken = default);
}

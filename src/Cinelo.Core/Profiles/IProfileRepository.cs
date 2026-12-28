namespace Cinelo.Core.Profiles;

public interface IProfileRepository
{
    Task<IReadOnlyList<Profile>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Profile> AddAsync(string name, ProfileKind kind, ProfileSource source, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task UpdateAsync(long profileId, string name, ProfileKind kind, ProfileSource source, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task DeleteAsync(long profileId, CancellationToken cancellationToken = default);

    Task ResetRankingAsync(long profileId, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<long, int>> CountErasedDuelsAsync(DateTimeOffset now, CancellationToken cancellationToken = default);

    Task UndoResetAsync(long profileId, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task MarkUsedAsync(long profileId, DateTimeOffset timestamp, CancellationToken cancellationToken = default);
}

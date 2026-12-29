namespace MooltyMovie.Core.Duels;

public interface IDuelRepository
{
    Task<IReadOnlyList<DuelSummary>> GetHistoryNewestFirstAsync(long profileId, CancellationToken cancellationToken = default);

    Task<int> CountDecidedAsync(long profileId, CancellationToken cancellationToken = default);

    Task SaveAsync(DuelRecord duel, CancellationToken cancellationToken = default);

    Task<DuelRecord?> UndoLastAsync(long profileId, CancellationToken cancellationToken = default);
}

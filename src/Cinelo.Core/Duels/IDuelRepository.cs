namespace Cinelo.Core.Duels;

public interface IDuelRepository
{
    Task<IReadOnlyList<DuelSummary>> GetHistoryNewestFirstAsync(CancellationToken cancellationToken = default);

    Task<int> CountDecidedAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(DuelRecord duel, CancellationToken cancellationToken = default);

    Task<DuelRecord?> UndoLastAsync(CancellationToken cancellationToken = default);
}

namespace MooltyMovie.ViewModels;

public interface IDuelAnimator
{
    Task PlayChoiceAsync(DuelSide winner);

    Task PlaySkipAsync();

    Task PlayExclusionAsync(DuelSide side);

    Task ShowOutcomeAsync(DuelResultViewModel duel);
}

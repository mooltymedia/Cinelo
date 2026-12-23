using Cinelo.Core.Profiles;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cinelo.ViewModels;

public partial class ProfileEditViewModel(long id, string name, ProfileKind kind, ProfileSource source, int duelCount = 0) : ObservableObject
{
    public long Id { get; } = id;

    public bool IsNew => Id == 0;

    public string OriginalName { get; } = name;

    public ProfileKind OriginalKind { get; } = kind;

    public ProfileSource OriginalSource { get; } = source;

    public int DuelCount { get; } = duelCount;

    public string DuelCountText => IsNew
        ? "Nouveau profil"
        : DuelCount == 0 ? "Aucun duel" : FrenchFormat.Count(DuelCount, "duel", "duels");

    [ObservableProperty]
    public partial string Name { get; set; } = name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChild))]
    public partial ProfileKind Kind { get; set; } = kind;

    public bool IsChild
    {
        get => Kind == ProfileKind.Child;
        set => Kind = value ? ProfileKind.Child : ProfileKind.General;
    }

    [ObservableProperty]
    public partial ProfileSource Source { get; set; } = source;

    public bool HasChanges => !string.Equals(Name.Trim(), OriginalName, StringComparison.Ordinal) || Kind != OriginalKind || Source != OriginalSource;

    public bool HidesRankedMovies => !IsNew && Source != OriginalSource && Source != ProfileSource.Both && DuelCount > 0;

    public bool BecomesChildWithRanking => !IsNew && IsChild && OriginalKind != ProfileKind.Child && DuelCount > 0;
}

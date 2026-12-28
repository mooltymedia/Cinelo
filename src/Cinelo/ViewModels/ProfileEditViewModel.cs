using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cinelo.ViewModels;

public partial class ProfileEditViewModel(long id, string name, ProfileKind kind, ProfileSource source, int duelCount = 0, int erasedDuelCount = 0) : ObservableObject
{
    public long Id { get; } = id;

    public bool IsNew => Id == 0;

    public string OriginalName { get; } = name;

    public ProfileKind OriginalKind { get; } = kind;

    public ProfileSource OriginalSource { get; } = source;

    public int DuelCount { get; } = duelCount;

    public bool CanUndoReset { get; } = erasedDuelCount > 0;

    public string UndoResetText { get; } = TextFormat.Fill(
        Strings.Profiles_UndoReset, TextFormat.Count(erasedDuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other));

    public string DuelCountText => IsNew
        ? Strings.Profiles_New
        : DuelCount == 0 ? Strings.Profiles_NoDuel : TextFormat.Count(DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other);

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

using CommunityToolkit.Mvvm.ComponentModel;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Profiles;

namespace MooltyMovie.ViewModels;

public partial class ProfileEditViewModel(long id, string name, MovieSelection movieSelection, int duelCount = 0, int erasedDuelCount = 0) : ObservableObject
{
    public long Id { get; } = id;

    public bool IsNew => Id == 0;

    public string OriginalName { get; } = name;

    public MovieSelection OriginalSelection { get; } = movieSelection;

    public IReadOnlyList<MovieSelectionChoice> Selections { get; } = MovieSelectionChoice.All;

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
    public partial MovieSelection MovieSelection { get; set; } = movieSelection;

    public bool HasChanges => MovieSelection != OriginalSelection || !string.Equals(Name.Trim(), OriginalName, StringComparison.Ordinal);
}

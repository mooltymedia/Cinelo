using CommunityToolkit.Mvvm.ComponentModel;

namespace Cinelo.ViewModels;

public partial class ProfileEditViewModel(long id, string name, bool isChild) : ObservableObject
{
    public long Id { get; } = id;

    public bool IsNew => Id == 0;

    public string OriginalName { get; } = name;

    public bool OriginalIsChild { get; } = isChild;

    [ObservableProperty]
    public partial string Name { get; set; } = name;

    [ObservableProperty]
    public partial bool IsChild { get; set; } = isChild;

    public bool HasChanges => !string.Equals(Name.Trim(), OriginalName, StringComparison.Ordinal) || IsChild != OriginalIsChild;
}

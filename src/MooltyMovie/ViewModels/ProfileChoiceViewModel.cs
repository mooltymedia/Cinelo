using MooltyMovie.Core.Profiles;

namespace MooltyMovie.ViewModels;

public sealed class ProfileChoiceViewModel(Profile profile, bool isCurrent)
{
    public Profile Profile { get; } = profile;

    public string Name => Profile.Name;

    public bool IsCurrent { get; } = isCurrent;
}

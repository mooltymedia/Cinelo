using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed class ProfileChoiceViewModel(Profile profile, bool isCurrent)
{
    public Profile Profile { get; } = profile;

    public string Name => Profile.Name;

    public string Kind => Profile.IsChild ? "Profil enfant" : "Profil adulte";

    public bool IsCurrent { get; } = isCurrent;
}

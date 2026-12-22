using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed class ProfileChoiceViewModel(Profile profile, bool isCurrent)
{
    public Profile Profile { get; } = profile;

    public string Name => Profile.Name;

    public string KindText => Profile.Kind switch
    {
        ProfileKind.Child => "Profil enfant",
        ProfileKind.Arthouse => "Profil cinéma d'auteur",
        _ => "Profil avec tous les films",
    };

    public bool IsCurrent { get; } = isCurrent;
}

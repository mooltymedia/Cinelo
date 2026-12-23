using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed class ProfileChoiceViewModel(Profile profile, bool isCurrent)
{
    public Profile Profile { get; } = profile;

    public string Name => Profile.Name;

    public string KindText => Profile.Kind == ProfileKind.Child ? $"Profil enfant · {SourceLabel}" : SourceLabel;

    private string SourceLabel => Profile.Source switch
    {
        ProfileSource.Catalog => "Films connus",
        ProfileSource.Both => "Mon dossier et films connus",
        _ => "Mon dossier",
    };

    public bool IsCurrent { get; } = isCurrent;
}

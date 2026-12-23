using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed class ProfileChoiceViewModel(Profile profile, bool isCurrent)
{
    public Profile Profile { get; } = profile;

    public string Name => Profile.Name;

    public string KindText => Profile.Kind == ProfileKind.Child ? TextFormat.Fill(Strings.Profiles_ChildWithSource, SourceLabel) : SourceLabel;

    private string SourceLabel => Profile.Source switch
    {
        ProfileSource.Catalog => Strings.Source_Catalog,
        ProfileSource.Both => Strings.Source_LibraryAndCatalog,
        _ => Strings.Source_Library,
    };

    public bool IsCurrent { get; } = isCurrent;
}

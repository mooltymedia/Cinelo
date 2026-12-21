using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed class ProfileChoiceViewModel(Profile profile, bool isCurrent)
{
    public Profile Profile { get; } = profile;

    public const string AdultGlyph = "\uE77B";

    public const string ChildGlyph = "\uE76E";

    public string Name => Profile.Name;

    public string Glyph => Profile.IsChild ? ChildGlyph : AdultGlyph;

    public string Kind => Profile.IsChild ? "Profil enfant" : "Profil adulte";

    public bool IsCurrent { get; } = isCurrent;
}

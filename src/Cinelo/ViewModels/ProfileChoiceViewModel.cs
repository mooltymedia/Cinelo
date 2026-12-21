using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed class ProfileChoiceViewModel(Profile profile, bool isCurrent)
{
    public Profile Profile { get; } = profile;

    public string Name => Profile.IsChild ? $"{Profile.Name} (enfant)" : Profile.Name;

    public bool IsCurrent { get; } = isCurrent;
}

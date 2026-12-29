namespace MooltyMovie.Core.Profiles;

public sealed class ProfileContext
{
    public Profile Current { get; private set; } = Profile.Default;

    public void Set(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        Current = profile;
    }
}

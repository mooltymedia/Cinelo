using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed record ProfileSourceOption(ProfileSource Source, string Label);

public static class ProfileSourceOptions
{
    public static IReadOnlyList<ProfileSourceOption> All { get; } =
    [
        new(ProfileSource.Library, "Mon dossier"),
        new(ProfileSource.Catalog, "Films connus"),
        new(ProfileSource.Both, "Les deux"),
    ];
}

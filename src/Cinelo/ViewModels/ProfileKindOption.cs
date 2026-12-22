using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed record ProfileKindOption(ProfileKind Kind, string Label);

public static class ProfileKindOptions
{
    public static IReadOnlyList<ProfileKindOption> All { get; } =
    [
        new(ProfileKind.General, "Tous les films"),
        new(ProfileKind.Child, "Enfant"),
        new(ProfileKind.Arthouse, "Cinéma d'auteur"),
    ];
}

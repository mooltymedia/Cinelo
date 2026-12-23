using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;

namespace Cinelo.ViewModels;

public sealed record ProfileSourceOption(ProfileSource Source, string Label);

public static class ProfileSourceOptions
{
    public static IReadOnlyList<ProfileSourceOption> All { get; } =
    [
        new(ProfileSource.Library, Strings.Source_Library),
        new(ProfileSource.Catalog, Strings.Source_Catalog),
        new(ProfileSource.Both, Strings.Source_Both),
    ];
}

namespace Cinelo.Core.Profiles;

public enum ProfileSource
{
    Library,
    Catalog,
    Both,
}

public static class ProfileSourceCodes
{
    public const string Library = "library";
    public const string Catalog = "catalog";
    public const string Both = "both";

    public static string ToCode(ProfileSource source) => source switch
    {
        ProfileSource.Library => Library,
        ProfileSource.Catalog => Catalog,
        ProfileSource.Both => Both,
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };
}

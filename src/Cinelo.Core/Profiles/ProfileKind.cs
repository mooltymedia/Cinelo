namespace Cinelo.Core.Profiles;

public enum ProfileKind
{
    General,
    Child,
    Arthouse,
}

public static class ProfileKindCodes
{
    public const string General = "general";
    public const string Child = "child";
    public const string Arthouse = "arthouse";

    public static string ToCode(ProfileKind kind) => kind switch
    {
        ProfileKind.General => General,
        ProfileKind.Child => Child,
        ProfileKind.Arthouse => Arthouse,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}

namespace Cinelo.Core.Profiles;

public enum ProfileKind
{
    General,
    Child,
}

public static class ProfileKindCodes
{
    public const string General = "general";
    public const string Child = "child";

    public static string ToCode(ProfileKind kind) => kind switch
    {
        ProfileKind.General => General,
        ProfileKind.Child => Child,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}

namespace MooltyMovie.Core.Movies;

public enum MovieExclusion
{
    NotSeen = 1,
    NotInterested = 2,
}

public static class MovieExclusionCodes
{
    public const string NotSeen = "not_seen";
    public const string NotInterested = "not_interested";

    public static string? ToCode(MovieExclusion? exclusion) => exclusion switch
    {
        null => null,
        MovieExclusion.NotSeen => NotSeen,
        MovieExclusion.NotInterested => NotInterested,
        _ => throw new ArgumentOutOfRangeException(nameof(exclusion), exclusion, null),
    };
}

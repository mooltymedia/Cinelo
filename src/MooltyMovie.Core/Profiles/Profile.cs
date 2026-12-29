namespace MooltyMovie.Core.Profiles;

public sealed class Profile
{
    public const long DefaultId = 1;

    public static Profile Default { get; } = new() { Id = DefaultId, Name = "Moi" };

    public long Id { get; init; }

    public required string Name { get; init; }

    public MovieSelection MovieSelection { get; init; } = MovieSelection.French;

    public DateTimeOffset? LastUsedAt { get; init; }

    public int DuelCount { get; init; }
}

namespace Cinelo.Core.Profiles;

public sealed class Profile
{
    public const long DefaultId = 1;

    public static Profile Default { get; } = new() { Id = DefaultId, Name = "Moi" };

    public long Id { get; init; }

    public required string Name { get; init; }

    public ProfileKind Kind { get; init; }

    public ProfileSource Source { get; init; }

    public DateTimeOffset? LastUsedAt { get; init; }

    public int DuelCount { get; init; }
}

using System.Text.Json.Serialization;

namespace Cinelo.Core.Exchange;

public sealed class ProfileFile
{
    public const string FormatName = "cinelo-profile";
    public const int CurrentVersion = 1;
    public const string Extension = ".cinelo";

    public string? Format { get; init; }

    public int Version { get; init; }

    public DateTimeOffset ExportedAt { get; init; }

    public string? Name { get; init; }

    public string? Kind { get; init; }

    public string? Source { get; init; }

    public IReadOnlyList<ProfileFileMovie>? Movies { get; init; }

    public IReadOnlyList<ProfileFileDuel>? Duels { get; init; }

    [JsonIgnore]
    public int DecidedDuelCount => Duels?.Count(duel => duel.Winner is not null) ?? 0;
}

public sealed class ProfileFileMovie
{
    public string? Title { get; init; }

    public string? OriginalTitle { get; init; }

    public int? ReleaseYear { get; init; }

    public int? RuntimeMinutes { get; init; }

    public string? Director { get; init; }

    public string? Genres { get; init; }

    public string? CatalogId { get; init; }

    public string? CatalogThemes { get; init; }

    public int? TmdbId { get; init; }

    public bool? ForChildren { get; init; }

    public double? EloRating { get; init; }

    public int DuelCount { get; init; }

    public int WinCount { get; init; }

    public string? ExclusionReason { get; init; }

    public DateTimeOffset? LastDuelAt { get; init; }

    public bool? InLibrary { get; init; }
}

public sealed class ProfileFileDuel
{
    public int Left { get; init; }

    public int Right { get; init; }

    public int? Winner { get; init; }

    public double LeftEloBefore { get; init; }

    public double RightEloBefore { get; init; }

    public double LeftEloAfter { get; init; }

    public double RightEloAfter { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}

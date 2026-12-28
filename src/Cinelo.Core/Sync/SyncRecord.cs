using System.Text.Json;
using System.Text.Json.Serialization;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;

namespace Cinelo.Core.Sync;

public sealed record SyncRecord
{
    public const string Movie = "movie";
    public const string Profile = "profile";
    public const string Duel = "duel";
    public const string Exclusion = "exclusion";

    public string Entity { get; init; } = string.Empty;

    public string Id { get; init; } = string.Empty;

    public bool? IsDeleted { get; init; }

    public DateTimeOffset? UpdatedAt { get; init; }

    public string? Name { get; init; }

    public string? Kind { get; init; }

    public string? Source { get; init; }

    public long? ResetPosition { get; init; }

    public string? Title { get; init; }

    public string? OriginalTitle { get; init; }

    public int? ReleaseYear { get; init; }

    public int? RuntimeMinutes { get; init; }

    public string? Director { get; init; }

    public string? Genres { get; init; }

    public string? CatalogId { get; init; }

    public string? CatalogThemes { get; init; }

    public int? TmdbId { get; init; }

    public string? TmdbPosterPath { get; init; }

    public bool? IsAdult { get; init; }

    public bool? ForChildren { get; init; }

    public bool? InLibrary { get; init; }

    public DateTimeOffset? LibraryUpdatedAt { get; init; }

    public string? ProfileId { get; init; }

    public string? MovieId { get; init; }

    public string? ExclusionReason { get; init; }

    public string? LeftMovieId { get; init; }

    public string? RightMovieId { get; init; }

    public string? WinnerMovieId { get; init; }

    public long? Position { get; init; }

    public DateTimeOffset? CreatedAt { get; init; }

    public double? LeftEloBefore { get; init; }

    public double? RightEloBefore { get; init; }

    public double? LeftEloAfter { get; init; }

    public double? RightEloAfter { get; init; }

    [JsonIgnore]
    public bool IsKnown => Entity is Movie or Profile or Duel or Exclusion;

    [JsonIgnore]
    public bool IsValid => !string.IsNullOrEmpty(Id) && Entity switch
    {
        Movie => !string.IsNullOrWhiteSpace(Title),
        Profile => IsDeleted == true || (
            !string.IsNullOrWhiteSpace(Name)
            && UpdatedAt is not null
            && Kind is (ProfileKindCodes.General or ProfileKindCodes.Child)
            && Source is (ProfileSourceCodes.Library or ProfileSourceCodes.Catalog or ProfileSourceCodes.Both)),
        Duel => ProfileId is not null && (IsDeleted == true || (
            LeftMovieId is not null
            && RightMovieId is not null
            && LeftMovieId != RightMovieId
            && (WinnerMovieId is null || WinnerMovieId == LeftMovieId || WinnerMovieId == RightMovieId)
            && Position is > 0
            && CreatedAt is not null
            && LeftEloBefore is not null
            && RightEloBefore is not null
            && LeftEloAfter is not null
            && RightEloAfter is not null)),
        Exclusion => ProfileId is not null
            && MovieId is not null
            && UpdatedAt is not null
            && ExclusionReason is (null or MovieExclusionCodes.NotSeen or MovieExclusionCodes.NotInterested),
        _ => false,
    };

    public static SyncRecord? FromJson(ReadOnlySpan<byte> json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, SyncJsonContext.Default.SyncRecord);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public byte[] ToJson() => JsonSerializer.SerializeToUtf8Bytes(this, SyncJsonContext.Default.SyncRecord);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SyncRecord))]
internal sealed partial class SyncJsonContext : JsonSerializerContext;

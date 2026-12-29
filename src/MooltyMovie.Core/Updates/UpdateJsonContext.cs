using System.Text.Json.Serialization;

namespace MooltyMovie.Core.Updates;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ReleaseResponse))]
internal sealed partial class UpdateJsonContext : JsonSerializerContext;

internal sealed record ReleaseResponse(string? TagName, IReadOnlyList<ReleaseAssetResponse>? Assets);

internal sealed record ReleaseAssetResponse(string? Name, long Size, string? Digest);

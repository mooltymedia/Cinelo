using System.Text.Json.Serialization;

namespace Cinelo.Core.Tmdb;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(TmdbMovieResponse))]
internal sealed partial class TmdbJsonContext : JsonSerializerContext;

internal sealed record TmdbMovieResponse(
    int Id,
    string? Title,
    string? OriginalTitle,
    string? ReleaseDate,
    int? Runtime,
    string? Overview,
    string? PosterPath,
    bool? Adult,
    IReadOnlyList<TmdbGenreResponse>? Genres,
    TmdbCreditsResponse? Credits);

internal sealed record TmdbGenreResponse(int Id, string Name);

internal sealed record TmdbCreditsResponse(IReadOnlyList<TmdbCrewMemberResponse>? Crew);

internal sealed record TmdbCrewMemberResponse(string Name, string? Job);

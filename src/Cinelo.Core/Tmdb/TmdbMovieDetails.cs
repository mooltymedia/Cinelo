namespace Cinelo.Core.Tmdb;

public sealed record TmdbMovieDetails(
    int TmdbId,
    string Title,
    string? OriginalTitle,
    int? ReleaseYear,
    int? RuntimeMinutes,
    string? Genres,
    string? Director,
    string? Overview,
    string? PosterPath,
    bool? IsAdult);

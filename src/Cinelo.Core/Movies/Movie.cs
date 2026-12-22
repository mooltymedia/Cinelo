namespace Cinelo.Core.Movies;

public sealed class Movie
{
    public const double InitialEloRating = 1500;

    public long Id { get; init; }

    public int? TmdbId { get; init; }

    public required string FileName { get; init; }

    public required string Title { get; init; }

    public string? OriginalTitle { get; init; }

    public int? ReleaseYear { get; init; }

    public int? RuntimeMinutes { get; init; }

    public string? Genres { get; init; }

    public string? Director { get; init; }

    public string? Overview { get; init; }

    public string? TmdbPosterPath { get; init; }

    public string? PosterFileName { get; init; }

    public DateTimeOffset? MetadataUpdatedAt { get; init; }

    public double EloRating { get; init; } = InitialEloRating;

    public int DuelCount { get; init; }

    public int WinCount { get; init; }

    public bool? ForChildren { get; init; }

    public bool IsForChildren => ForChildren ?? ChildrenMovies.MatchesGenres(Genres);

    public bool? ForArthouse { get; init; }

    public bool IsForArthouse => ForArthouse ?? ArthouseMovies.Matches(this);

    public bool IsPresent { get; init; } = true;

    public MovieExclusion? Exclusion { get; init; }

    public bool IsExcluded => Exclusion is not null;

    public bool CanDuel => IsPresent && !IsExcluded;

    public DateTimeOffset? LastDuelAt { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}

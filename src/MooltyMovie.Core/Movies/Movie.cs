using MooltyMovie.Core.Catalog;

namespace MooltyMovie.Core.Movies;

public sealed class Movie
{
    public const double InitialEloRating = 1500;

    public long Id { get; init; }

    public required string CatalogId { get; init; }

    public bool IsInCatalog { get; init; }

    public required string Title { get; init; }

    public string DisplayTitle => CatalogTitles.Display(this);

    public string? OriginalTitle { get; init; }

    public int? ReleaseYear { get; init; }

    public int? RuntimeMinutes { get; init; }

    public string? Director { get; init; }

    public double EloRating { get; init; } = InitialEloRating;

    public int DuelCount { get; init; }

    public int WinCount { get; init; }

    public MovieExclusion? Exclusion { get; init; }

    public bool IsExcluded => Exclusion is not null;

    public DateTimeOffset? LastDuelAt { get; init; }
}

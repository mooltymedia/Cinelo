using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Profiles;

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

    public string? Region { get; init; }

    public MovieSelection Selection { get; init; } = MovieSelection.French;

    public bool IsSelected { get; init; } = true;

    public double EloRating { get; init; } = InitialEloRating;

    public int DuelCount { get; init; }

    public int WinCount { get; init; }

    public MovieExclusion? Exclusion { get; init; }

    public bool IsExcluded => Exclusion is not null;

    public bool IsPlayable => IsSelected && !IsExcluded;

    public DateTimeOffset? LastDuelAt { get; init; }
}

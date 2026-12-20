using System.Globalization;
using System.Windows.Media;
using Cinelo.Core.Movies;

namespace Cinelo.ViewModels;

public sealed class MovieCardViewModel(Movie movie, ImageSource? poster)
{
    private const int MaximumGenreCount = 2;

    public Movie Movie { get; } = movie;

    public ImageSource? Poster { get; } = poster;

    public bool HasPoster => Poster is not null;

    public string Title => Movie.Title;

    public string Details => string.Join(
        " · ",
        new[] { Movie.ReleaseYear?.ToString(CultureInfo.InvariantCulture), FormatRuntime(Movie.RuntimeMinutes) }
            .Where(part => !string.IsNullOrEmpty(part)));

    public string? Director => Movie.Director;

    public string? Genres => Movie.Genres is null
        ? null
        : string.Join(", ", Movie.Genres.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Take(MaximumGenreCount));

    public string? Overview => Movie.Overview;

    internal static string? FormatRuntime(int? minutes) => minutes switch
    {
        null or <= 0 => null,
        < 60 => $"{minutes} min",
        _ => $"{minutes / 60} h {minutes % 60:00}",
    };
}

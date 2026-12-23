using System.Globalization;
using System.Windows.Media;
using Cinelo.Core.Localization;
using Cinelo.Core.Movies;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cinelo.ViewModels;

public sealed partial class MovieCardViewModel(Movie movie, ImageSource? poster, MovieStatsViewModel? stats = null, int? rank = null) : ObservableObject
{
    public int? Rank { get; } = rank;

    [ObservableProperty]
    public partial CardHighlight Highlight { get; set; }

    public Movie Movie { get; } = movie;

    public ImageSource? Poster { get; } = poster;

    public bool HasPoster => Poster is not null;

    public MovieStatsViewModel? Stats { get; } = stats;

    public bool HasStats => Stats is not null;

    public string Title => Movie.DisplayTitle;

    public string Details => string.Join(
        " · ",
        new[] { Movie.ReleaseYear?.ToString(CultureInfo.InvariantCulture), FormatRuntime(Movie.RuntimeMinutes), Movie.Director }
            .Where(part => !string.IsNullOrEmpty(part)));

    internal static string? FormatRuntime(int? minutes) => minutes switch
    {
        null or <= 0 => null,
        < 60 => TextFormat.Fill(Strings.Format_Minutes, minutes),
        _ => TextFormat.Fill(Strings.Format_HoursMinutes, minutes / 60, minutes % 60),
    };
}

using System.Globalization;
using System.IO;
using Cinelo.Core.Configuration;
using Cinelo.Core.Movies;
using Cinelo.Core.Ranking;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class RankingViewModel(IMovieRepository movieRepository, CineloPaths paths) : ObservableObject
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private IReadOnlyList<RankingRowViewModel> _allRows = [];

    [ObservableProperty]
    public partial IReadOnlyList<RankingRowViewModel> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowUnranked { get; set; }

    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var movies = await movieRepository.GetAllAsync(cancellationToken);
        var entries = RankingBuilder.Build(movies);

        _allRows = [.. entries.Select(entry => new RankingRowViewModel(entry, GetPosterPath(entry.Movie)))];

        var rankedCount = entries.Count(entry => entry.IsRanked);
        var unrankedCount = entries.Count - rankedCount;
        Summary = rankedCount switch
        {
            0 => "Aucun film classé pour l'instant",
            1 => "1 film classé",
            _ => string.Create(French, $"{rankedCount:N0} films classés"),
        };

        if (unrankedCount > 0)
        {
            Summary += string.Create(French, $" · {unrankedCount:N0} sans duel");
        }

        ApplyFilter();
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnShowUnrankedChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        var search = SearchText.Trim();

        Rows = [.. _allRows.Where(row =>
            (ShowUnranked || row.Entry.IsRanked)
            && (search.Length == 0 || row.Matches(search)))];

        IsEmpty = Rows.Count == 0;
    }

    private string? GetPosterPath(Movie movie) =>
        movie.PosterFileName is null ? null : Path.Combine(paths.PostersDirectory, movie.PosterFileName);
}

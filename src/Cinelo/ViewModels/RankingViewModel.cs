using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using Cinelo.Core.Configuration;
using Cinelo.Core.Movies;
using Cinelo.Core.Ranking;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class RankingViewModel(IMovieRepository movieRepository, CineloPaths paths, TimeProvider timeProvider) : ObservableObject
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private IReadOnlyList<RankingRowViewModel> _allRows = [];

    public ObservableCollection<RankingRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowUnranked { get; set; }

    [ObservableProperty]
    public partial bool ShowExcluded { get; set; }

    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var movies = await movieRepository.GetAllAsync(cancellationToken);
        var entries = RankingBuilder.Build(movies);

        _allRows = [.. entries.Select(entry => new RankingRowViewModel(entry, GetPosterPath(entry.Movie)))];
        Summary = FormatSummary(entries);
        ApplyFilter();
    }

    private static bool CanMarkNotSeen(RankingRowViewModel? row) => row is not null && row.Exclusion != MovieExclusion.NotSeen;

    [RelayCommand(CanExecute = nameof(CanMarkNotSeen))]
    private Task MarkNotSeenAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetExclusionAsync(row, MovieExclusion.NotSeen, cancellationToken);

    private static bool CanMarkNotInterested(RankingRowViewModel? row) => row is not null && row.Exclusion != MovieExclusion.NotInterested;

    [RelayCommand(CanExecute = nameof(CanMarkNotInterested))]
    private Task MarkNotInterestedAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetExclusionAsync(row, MovieExclusion.NotInterested, cancellationToken);

    private static bool CanRestore(RankingRowViewModel? row) => row is { IsExcluded: true };

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task RestoreAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetExclusionAsync(row, null, cancellationToken);

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnShowUnrankedChanged(bool value) => ApplyFilter();

    partial void OnShowExcludedChanged(bool value) => ApplyFilter();

    private async Task SetExclusionAsync(RankingRowViewModel? row, MovieExclusion? exclusion, CancellationToken cancellationToken)
    {
        if (row is null)
        {
            return;
        }

        try
        {
            ErrorMessage = string.Empty;
            await movieRepository.SetExclusionAsync(row.MovieId, exclusion, timeProvider.GetUtcNow(), cancellationToken);
            await LoadAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = $"Erreur : {exception.Message}";
        }
    }

    private void ApplyFilter()
    {
        var search = SearchText.Trim();

        var visible = _allRows
            .Where(row => row.IsExcluded ? ShowExcluded : ShowUnranked || row.Entry.IsRanked)
            .Where(row => search.Length == 0 || row.Matches(search))
            .ToList();

        SyncRows(visible);
        IsEmpty = Rows.Count == 0;
    }

    private void SyncRows(List<RankingRowViewModel> visible)
    {
        for (var index = 0; index < visible.Count; index++)
        {
            if (index >= Rows.Count)
            {
                Rows.Add(visible[index]);
            }
            else if (!Rows[index].IsSameAs(visible[index]))
            {
                Rows[index] = visible[index];
            }
        }

        while (Rows.Count > visible.Count)
        {
            Rows.RemoveAt(Rows.Count - 1);
        }
    }

    private static string FormatSummary(IReadOnlyList<RankingEntry> entries)
    {
        var rankedCount = entries.Count(entry => entry.IsRanked);
        var excludedCount = entries.Count(entry => entry.IsExcluded);
        var unrankedCount = entries.Count - rankedCount - excludedCount;

        var summary = rankedCount switch
        {
            0 => "Aucun film classé pour l'instant",
            1 => "1 film classé",
            _ => string.Create(French, $"{rankedCount:N0} films classés"),
        };

        if (unrankedCount > 0)
        {
            summary += string.Create(French, $" · {unrankedCount:N0} sans duel");
        }

        if (excludedCount > 0)
        {
            summary += excludedCount == 1 ? " · 1 écarté" : string.Create(French, $" · {excludedCount:N0} écartés");
        }

        return summary;
    }

    private string? GetPosterPath(Movie movie) =>
        movie.PosterFileName is null ? null : Path.Combine(paths.PostersDirectory, movie.PosterFileName);
}

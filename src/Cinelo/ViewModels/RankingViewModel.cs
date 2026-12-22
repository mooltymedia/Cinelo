using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using Cinelo.Core.Configuration;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Core.Ranking;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class RankingViewModel(
    IMovieRepository movieRepository,
    ProfileContext profileContext,
    CineloPaths paths,
    TimeProvider timeProvider) : ObservableObject
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private IReadOnlyList<RankingRowViewModel> _allRows = [];

    public ObservableCollection<RankingRowViewModel> Rows { get; } = [];

    public string ProfileName => profileContext.Current.Name;

    public bool ShowAudienceOptions => profileContext.Current.Kind == ProfileKind.General;

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRankedView), nameof(IsUnrankedView), nameof(IsExcludedView), nameof(EmptyMessage), nameof(ShowSections))]
    public partial RankingView View { get; set; }

    [ObservableProperty]
    public partial string RankedTabText { get; private set; } = "Classés";

    [ObservableProperty]
    public partial string UnrankedTabText { get; private set; } = "Sans duel";

    [ObservableProperty]
    public partial string ExcludedTabText { get; private set; } = "Écartés";

    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    public bool IsRankedView
    {
        get => View == RankingView.Ranked;
        set => SetView(value, RankingView.Ranked);
    }

    public bool IsUnrankedView
    {
        get => View == RankingView.Unranked;
        set => SetView(value, RankingView.Unranked);
    }

    public bool IsExcludedView
    {
        get => View == RankingView.Excluded;
        set => SetView(value, RankingView.Excluded);
    }

    public string EmptyMessage => SearchText.Trim().Length > 0
        ? "Aucun film ne correspond à la recherche."
        : View switch
        {
            RankingView.Ranked => "Aucun film classé pour l'instant : joue quelques duels.",
            RankingView.Unranked => "Tous les films ont déjà eu au moins un duel.",
            _ => "Aucun film écarté. Clic droit ou ⋯ sur un film pour l'écarter.",
        };

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var movies = await movieRepository.GetForProfileAsync(profileContext.Current, cancellationToken);
        var entries = RankingBuilder.Build(movies);

        _allRows = CreateRows(entries);

        var rankedCount = entries.Count(entry => entry.IsRanked);
        var excludedCount = entries.Count(entry => entry.IsExcluded);
        var unrankedCount = entries.Count - rankedCount - excludedCount;

        RankedTabText = string.Create(French, $"Classés ({rankedCount:N0})");
        UnrankedTabText = string.Create(French, $"Sans duel ({unrankedCount:N0})");
        ExcludedTabText = string.Create(French, $"Écartés ({excludedCount:N0})");
        Summary = FormatSummary(rankedCount, unrankedCount, excludedCount);
        ApplyFilter();
    }

    private List<RankingRowViewModel> CreateRows(IReadOnlyList<RankingEntry> entries)
    {
        var rows = new List<RankingRowViewModel>(entries.Count);
        var previousTier = RankTier.None;

        foreach (var entry in entries)
        {
            var tier = RankTiers.From(entry.Rank);
            var startsSection = entry.IsRanked && tier != previousTier;

            if (entry.IsRanked)
            {
                previousTier = tier;
            }

            rows.Add(new RankingRowViewModel(entry, GetPosterPath(entry.Movie), ShowAudienceOptions)
            {
                SectionTitle = startsSection ? RankTiers.SectionTitle(tier) : null,
            });
        }

        return rows;
    }

    private static bool CanExclude(RankingRowViewModel? row) => row is { IsExcluded: false };

    [RelayCommand(CanExecute = nameof(CanExclude))]
    private Task ExcludeAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetExclusionAsync(row, MovieExclusion.NotSeen, cancellationToken);

    private static bool CanRestore(RankingRowViewModel? row) => row is { IsExcluded: true };

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task RestoreAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetExclusionAsync(row, null, cancellationToken);

    private bool CanMarkForChildren(RankingRowViewModel? row) => ShowAudienceOptions && row is { IsForChildren: false };

    [RelayCommand(CanExecute = nameof(CanMarkForChildren))]
    private Task MarkForChildrenAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetForChildrenAsync(row, true, cancellationToken);

    private bool CanMarkNotForChildren(RankingRowViewModel? row) => ShowAudienceOptions && row is { IsForChildren: true };

    [RelayCommand(CanExecute = nameof(CanMarkNotForChildren))]
    private Task MarkNotForChildrenAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetForChildrenAsync(row, false, cancellationToken);

    private async Task SetForChildrenAsync(RankingRowViewModel? row, bool forChildren, CancellationToken cancellationToken)
    {
        if (row is null)
        {
            return;
        }

        try
        {
            ErrorMessage = string.Empty;
            var value = forChildren == ChildrenMovies.MatchesGenres(row.Entry.Movie.Genres) ? (bool?)null : forChildren;
            await movieRepository.SetForChildrenAsync(row.MovieId, value, timeProvider.GetUtcNow(), cancellationToken);
            await LoadAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = $"Erreur : {exception.Message}";
        }
    }

    private bool CanMarkForArthouse(RankingRowViewModel? row) => ShowAudienceOptions && row is { IsForArthouse: false };

    [RelayCommand(CanExecute = nameof(CanMarkForArthouse))]
    private Task MarkForArthouseAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetForArthouseAsync(row, true, cancellationToken);

    private bool CanMarkNotForArthouse(RankingRowViewModel? row) => ShowAudienceOptions && row is { IsForArthouse: true };

    [RelayCommand(CanExecute = nameof(CanMarkNotForArthouse))]
    private Task MarkNotForArthouseAsync(RankingRowViewModel? row, CancellationToken cancellationToken) =>
        SetForArthouseAsync(row, false, cancellationToken);

    private async Task SetForArthouseAsync(RankingRowViewModel? row, bool forArthouse, CancellationToken cancellationToken)
    {
        if (row is null)
        {
            return;
        }

        try
        {
            ErrorMessage = string.Empty;
            var value = forArthouse == ArthouseMovies.Matches(row.Entry.Movie) ? (bool?)null : forArthouse;
            await movieRepository.SetForArthouseAsync(row.MovieId, value, timeProvider.GetUtcNow(), cancellationToken);
            await LoadAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = $"Erreur : {exception.Message}";
        }
    }

    public bool ShowSections => View == RankingView.Ranked && SearchText.Trim().Length == 0;

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(EmptyMessage));
        OnPropertyChanged(nameof(ShowSections));
        ApplyFilter();
    }

    partial void OnViewChanged(RankingView value) => ApplyFilter();

    private void SetView(bool isSelected, RankingView view)
    {
        if (isSelected)
        {
            View = view;
        }
    }

    private async Task SetExclusionAsync(RankingRowViewModel? row, MovieExclusion? exclusion, CancellationToken cancellationToken)
    {
        if (row is null)
        {
            return;
        }

        try
        {
            ErrorMessage = string.Empty;
            await movieRepository.SetExclusionAsync(profileContext.Current.Id, row.MovieId, exclusion, timeProvider.GetUtcNow(), cancellationToken);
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
            .Where(IsInView)
            .Where(row => search.Length == 0 || row.Matches(search))
            .ToList();

        SyncRows(visible);
        IsEmpty = Rows.Count == 0;
    }

    private bool IsInView(RankingRowViewModel row) => View switch
    {
        RankingView.Ranked => row.Entry.IsRanked,
        RankingView.Unranked => !row.Entry.IsRanked && !row.IsExcluded,
        _ => row.IsExcluded,
    };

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

    private static string FormatSummary(int rankedCount, int unrankedCount, int excludedCount)
    {
        var total = rankedCount + unrankedCount + excludedCount;
        var summary = string.Create(French, $"{total:N0} films · {rankedCount:N0} classés · {unrankedCount:N0} sans duel");

        return excludedCount switch
        {
            0 => summary,
            1 => $"{summary} · 1 écarté",
            _ => string.Create(French, $"{summary} · {excludedCount:N0} écartés"),
        };
    }

    private string? GetPosterPath(Movie movie) =>
        movie.PosterFileName is null ? null : Path.Combine(paths.PostersDirectory, movie.PosterFileName);
}

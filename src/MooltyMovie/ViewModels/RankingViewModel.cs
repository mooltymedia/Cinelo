using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Profiles;
using MooltyMovie.Core.Players;
using MooltyMovie.Core.Ranking;

namespace MooltyMovie.ViewModels;

public partial class RankingViewModel(
    IMovieRepository movieRepository,
    ProfileContext profileContext,
    PlayersService players,
    TimeProvider timeProvider) : ObservableObject
{
    private IReadOnlyList<RankingRowViewModel> _allRows = [];
    private IReadOnlyList<RankingRowViewModel> _playersRows = [];

    public ObservableCollection<RankingRowViewModel> Rows { get; } = [];

    public string ProfileName => profileContext.Current.Name;

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRankedView), nameof(IsUnrankedView), nameof(IsExcludedView), nameof(IsPlayersView), nameof(EmptyMessage), nameof(ShowSections), nameof(MainFigureHeader), nameof(SecondFigureHeader))]
    public partial RankingView View { get; set; }

    [ObservableProperty]
    public partial string RankedTabText { get; private set; } = Strings.Ranking_RankedTab;

    [ObservableProperty]
    public partial string UnrankedTabText { get; private set; } = Strings.Ranking_UnrankedTab;

    [ObservableProperty]
    public partial string ExcludedTabText { get; private set; } = Strings.Ranking_ExcludedTab;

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

    public bool IsPlayersView
    {
        get => View == RankingView.Players;
        set => SetView(value, RankingView.Players);
    }

    public bool HasPlayersView => players.IsAvailable;

    public string MainFigureHeader => IsPlayersView ? Strings.Players_You : Strings.Stats_Elo;

    public string SecondFigureHeader => IsPlayersView ? Strings.Players_Tab : Strings.Ranking_DuelsColumn;

    public string EmptyMessage => SearchText.Trim().Length > 0
        ? Strings.Ranking_NoMatch
        : View switch
        {
            RankingView.Ranked => Strings.Ranking_EmptyRanked,
            RankingView.Unranked => Strings.Ranking_EmptyUnranked,
            RankingView.Players => Strings.Players_Empty,
            _ => Strings.Ranking_EmptyExcluded,
        };

    public Task RefreshAsync()
    {
        OnPropertyChanged(nameof(ProfileName));
        return LoadCommand.IsRunning ? Task.CompletedTask : LoadCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var movies = await movieRepository.GetForProfileAsync(profileContext.Current, cancellationToken);
        var entries = RankingBuilder.Build(movies);

        var playersRanks = players.RankAmong(movies);

        _allRows = CreateRows(entries, playersRanks);
        _playersRows = CreatePlayersRows(entries, playersRanks);

        var rankedCount = entries.Count(entry => entry.IsRanked);
        var excludedCount = entries.Count(entry => entry.IsExcluded);
        var unrankedCount = entries.Count - rankedCount - excludedCount;

        RankedTabText = TextFormat.Fill(Strings.Ranking_TabCount, Strings.Ranking_RankedTab, rankedCount);
        UnrankedTabText = TextFormat.Fill(Strings.Ranking_TabCount, Strings.Ranking_UnrankedTab, unrankedCount);
        ExcludedTabText = TextFormat.Fill(Strings.Ranking_TabCount, Strings.Ranking_ExcludedTab, excludedCount);
        Summary = FormatSummary(rankedCount, unrankedCount, excludedCount);
        ApplyFilter();
    }

    private static List<RankingRowViewModel> CreateRows(
        IReadOnlyList<RankingEntry> entries, IReadOnlyDictionary<long, PlayerRank> playersRanks)
    {
        var rows = new List<RankingRowViewModel>(entries.Count);
        var previousTier = RankTier.None;

        foreach (var entry in entries)
        {
            var tier = RankTiers.From(entry);
            var startsSection = entry.IsRanked && tier != previousTier;

            if (entry.IsRanked)
            {
                previousTier = tier;
            }

            rows.Add(new RankingRowViewModel(entry, playersRanks.GetValueOrDefault(entry.Movie.Id))
            {
                SectionTitle = startsSection ? RankTiers.SectionTitle(tier) : null,
            });
        }

        return rows;
    }

    private static List<RankingRowViewModel> CreatePlayersRows(
        IReadOnlyList<RankingEntry> entries, IReadOnlyDictionary<long, PlayerRank> playersRanks)
    {
        var rows = new List<RankingRowViewModel>(playersRanks.Count);
        var previousTier = RankTier.None;

        foreach (var entry in entries.Where(entry => playersRanks.ContainsKey(entry.Movie.Id)).OrderBy(entry => playersRanks[entry.Movie.Id].Rank))
        {
            var rank = playersRanks[entry.Movie.Id];
            var tier = RankTiers.From(rank.Rank);
            rows.Add(new RankingRowViewModel(entry, rank, isPlayersRow: true)
            {
                SectionTitle = tier == previousTier ? null : RankTiers.SectionTitle(tier),
            });
            previousTier = tier;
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

    public bool ShowSections => View is RankingView.Ranked or RankingView.Players && SearchText.Trim().Length == 0;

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
            ErrorMessage = TextFormat.Fill(Strings.Common_Error, exception.Message);
        }
    }

    private void ApplyFilter()
    {
        var search = SearchText.Trim();

        var visible = (IsPlayersView ? _playersRows : _allRows.Where(IsInView))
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
        var summary = TextFormat.Fill(Strings.Ranking_Summary, total, rankedCount, unrankedCount);

        return excludedCount == 0
            ? summary
            : $"{summary} · {TextFormat.Count(excludedCount, Strings.Count_Excluded_One, Strings.Count_Excluded_Other)}";
    }
}

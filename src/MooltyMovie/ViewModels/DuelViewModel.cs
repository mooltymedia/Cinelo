using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Duels;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Players;
using MooltyMovie.Core.Ranking;
using MooltyMovie.Core.Sounds;
using MooltyMovie.Services;

namespace MooltyMovie.ViewModels;

public partial class DuelViewModel(
    IDuelService duelService,
    IPosterImageLoader posterImageLoader,
    ISoundPlayer soundPlayer,
    PlayersService players,
    MooltyMovieSettings settings) : ObservableObject
{
    private DuelPair? _pair;
    private int _rankedMovieCount;
    private (long Left, long Right)? _shownPair;
    private (Movie Movie, DuelPair Pair)? _lastExclusion;
    private DuelSide? _selectedSide;
    private DuelSide? _hoveredSide;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDuel), nameof(ShowsWelcome))]
    [NotifyCanExecuteChangedFor(nameof(ChooseLeftCommand), nameof(ChooseRightCommand), nameof(SkipCommand), nameof(ExcludeLeftCommand), nameof(ExcludeRightCommand), nameof(SelectLeftCommand), nameof(SelectRightCommand), nameof(ConfirmSelectionCommand))]
    public partial MovieCardViewModel? LeftMovie { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDuel), nameof(ShowsWelcome))]
    [NotifyCanExecuteChangedFor(nameof(ChooseLeftCommand), nameof(ChooseRightCommand), nameof(SkipCommand), nameof(ExcludeLeftCommand), nameof(ExcludeRightCommand), nameof(SelectLeftCommand), nameof(SelectRightCommand), nameof(ConfirmSelectionCommand))]
    public partial MovieCardViewModel? RightMovie { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChooseLeftCommand), nameof(ChooseRightCommand), nameof(SkipCommand), nameof(ExcludeLeftCommand), nameof(ExcludeRightCommand), nameof(SelectLeftCommand), nameof(SelectRightCommand), nameof(ConfirmSelectionCommand), nameof(UndoCommand))]
    public partial bool IsWorking { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    public partial bool CanUndoLastDuel { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastAction), nameof(ShowsWelcome))]
    public partial string LastResultMessage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastDuel))]
    [NotifyPropertyChangedFor(nameof(HasLastAction), nameof(ShowsWelcome))]
    public partial DuelResultViewModel? LastDuel { get; private set; }

    public bool HasLastDuel => LastDuel is not null;

    public bool HasLastAction => HasLastDuel || !string.IsNullOrEmpty(LastResultMessage);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsWelcome))]
    public partial bool IsBeginner { get; private set; }

    public bool ShowsWelcome => IsBeginner && HasDuel && !HasLastAction;

    [ObservableProperty]
    public partial string DuelCountMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int RankedCount { get; set; }

    [ObservableProperty]
    public partial int StableCount { get; set; }

    [ObservableProperty]
    public partial int ReliableCount { get; set; }

    [ObservableProperty]
    public partial int PlayableCount { get; set; } = 1;

    [ObservableProperty]
    public partial string RankedText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StableText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ReliableText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LibraryTotalText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsLibraryProgressReady { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShowdown), nameof(ShowdownTitle), nameof(ShowdownSubtitle))]
    public partial DuelShowdown Showdown { get; private set; }

    public bool HasShowdown => Showdown != DuelShowdown.None;

    public string ShowdownTitle => DuelShowdowns.Title(Showdown);

    public string ShowdownSubtitle => DuelShowdowns.Subtitle(Showdown);

    [ObservableProperty]
    public partial bool HasNoMovies { get; private set; }

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    public bool HasDuel => LeftMovie is not null && RightMovie is not null;

    public IDuelAnimator? Animator { get; set; }

    public bool AnimationsEnabled => settings.Animations;

    public string KeyboardHint => settings.QuickKeyboardChoice
        ? Strings.Duel_QuickKeyboardHint
        : Strings.Duel_KeyboardHint;

    public async Task LoadNextAsync(CancellationToken cancellationToken = default)
    {
        OnPropertyChanged(nameof(KeyboardHint));

        await RunAsync(async () =>
        {
            var pair = await duelService.GetNextPairAsync(cancellationToken);
            HasNoMovies = pair is null;
            await ShowPairAsync(pair, cancellationToken);
            await UpdateDuelCountAsync(cancellationToken);
        });
    }

    public Task StartOverAsync(CancellationToken cancellationToken = default)
    {
        _pair = null;
        _lastExclusion = null;
        CanUndoLastDuel = false;
        LastDuel = null;
        LastResultMessage = string.Empty;
        IsLibraryProgressReady = false;
        IsBeginner = false;
        ApplyPair(null, null);
        return LoadNextAsync(cancellationToken);
    }

    public Task ReloadAfterRemoteChangesAsync(CancellationToken cancellationToken = default)
    {
        _lastExclusion = null;
        CanUndoLastDuel = false;
        return ReloadAsync(cancellationToken);
    }

    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        OnPropertyChanged(nameof(AnimationsEnabled));
        if (_pair is null)
        {
            await LoadNextAsync(cancellationToken);
            return;
        }

        OnPropertyChanged(nameof(KeyboardHint));
        var current = _pair;

        await RunAsync(async () =>
        {
            var pair = await duelService.RefreshPairAsync(current, cancellationToken);
            if (pair is null || !pair.Left.IsPlayable || !pair.Right.IsPlayable)
            {
                pair = await duelService.GetNextPairAsync(cancellationToken);
            }

            HasNoMovies = pair is null;
            var selectedSide = _selectedSide;
            await ShowPairAsync(pair, cancellationToken);
            if (pair is not null && pair.Left.Id == current.Left.Id && pair.Right.Id == current.Right.Id)
            {
                _selectedSide = selectedSide;
                UpdateHighlights();
            }

            await UpdateDuelCountAsync(cancellationToken);
        });
    }

    public void PreviewSide(DuelSide? side)
    {
        _hoveredSide = side;
        UpdateHighlights();
    }

    private bool CanChoose() => HasDuel && !IsWorking;

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ChooseLeftAsync(CancellationToken cancellationToken) => RecordAsync(DuelOutcome.LeftWins, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ChooseRightAsync(CancellationToken cancellationToken) => RecordAsync(DuelOutcome.RightWins, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task SkipAsync(CancellationToken cancellationToken) => RecordAsync(DuelOutcome.Skipped, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task SelectLeftAsync(CancellationToken cancellationToken) => SelectAsync(DuelSide.Left, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task SelectRightAsync(CancellationToken cancellationToken) => SelectAsync(DuelSide.Right, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ConfirmSelectionAsync(CancellationToken cancellationToken) => _selectedSide switch
    {
        DuelSide.Left => RecordAsync(DuelOutcome.LeftWins, cancellationToken),
        DuelSide.Right => RecordAsync(DuelOutcome.RightWins, cancellationToken),
        _ => Task.CompletedTask,
    };

    [RelayCommand]
    private void ClearSelection()
    {
        _selectedSide = null;
        _hoveredSide = null;
        UpdateHighlights();
    }

    private Task SelectAsync(DuelSide side, CancellationToken cancellationToken)
    {
        if (settings.QuickKeyboardChoice)
        {
            return RecordAsync(side == DuelSide.Left ? DuelOutcome.LeftWins : DuelOutcome.RightWins, cancellationToken);
        }

        _selectedSide = side;
        _hoveredSide = null;
        UpdateHighlights();
        return Task.CompletedTask;
    }

    private void UpdateHighlights()
    {
        var side = _hoveredSide ?? _selectedSide;

        LeftMovie?.Highlight = side switch
        {
            DuelSide.Left => CardHighlight.Selected,
            DuelSide.Right => CardHighlight.Dimmed,
            _ => CardHighlight.None,
        };

        RightMovie?.Highlight = side switch
        {
            DuelSide.Right => CardHighlight.Selected,
            DuelSide.Left => CardHighlight.Dimmed,
            _ => CardHighlight.None,
        };
    }

    private bool CanUndo() => CanUndoLastDuel && !IsWorking;

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ExcludeLeftAsync(CancellationToken cancellationToken) => ExcludeAsync(_pair?.Left, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ExcludeRightAsync(CancellationToken cancellationToken) => ExcludeAsync(_pair?.Right, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private async Task UndoAsync(CancellationToken cancellationToken)
    {
        if (_lastExclusion is { } exclusion)
        {
            await RunAsync(async () =>
            {
                soundPlayer.StopShowdown();
                soundPlayer.Play(SoundEffect.Undo);
                await duelService.SetExclusionAsync(exclusion.Movie.Id, null, cancellationToken);
                _lastExclusion = null;
                CanUndoLastDuel = false;
                ShowMessage(TextFormat.Fill(Strings.Duel_MovieRestored, exclusion.Movie.DisplayTitle));
                await ShowPairAsync(await duelService.RefreshPairAsync(exclusion.Pair, cancellationToken), cancellationToken);
                await UpdateDuelCountAsync(cancellationToken);
            });
            return;
        }

        await RunAsync(async () =>
        {
            soundPlayer.StopShowdown();
            soundPlayer.Play(SoundEffect.Undo);
            var pair = await duelService.UndoLastAsync(cancellationToken);
            CanUndoLastDuel = false;
            ShowMessage(Strings.Duel_ChoiceUndone);

            if (pair is not null)
            {
                await ShowPairAsync(pair, cancellationToken);
            }

            await UpdateDuelCountAsync(cancellationToken);
        });
    }

    private async Task RecordAsync(DuelOutcome outcome, CancellationToken cancellationToken)
    {
        if (_pair is null)
        {
            return;
        }

        var pair = _pair;

        await RunAsync(async () =>
        {
            soundPlayer.StopShowdown();
            soundPlayer.Play(outcome == DuelOutcome.Skipped ? SoundEffect.Skip : HasShowdown ? SoundEffect.ShowdownChoice : SoundEffect.Choice);
            var animation = AnimateAsync(animator => outcome switch
            {
                DuelOutcome.LeftWins => animator.PlayChoiceAsync(DuelSide.Left),
                DuelOutcome.RightWins => animator.PlayChoiceAsync(DuelSide.Right),
                _ => animator.PlaySkipAsync(),
            });

            var (duel, nextPair) = await Task.Run(
                async () =>
                {
                    var before = await duelService.GetRankingAsync(cancellationToken);
                    var result = await duelService.RecordAsync(pair, outcome, cancellationToken);
                    var after = outcome == DuelOutcome.Skipped ? null : await duelService.GetRankingAsync(cancellationToken);
                    var next = await duelService.GetNextPairAsync(cancellationToken);
                    return (after is null ? null : CreateResult(result, before, after), next);
                },
                cancellationToken);

            var outcomeAnimation = duel is null ? Task.CompletedTask : AnimateAsync(animator => animator.ShowOutcomeAsync(duel));

            var next = await PreparePairAsync(nextPair, cancellationToken);
            await Task.WhenAll(animation, outcomeAnimation);

            if (duel is null)
            {
                ShowMessage(Strings.Duel_Passed);
            }
            else
            {
                LastResultMessage = string.Empty;
                LastDuel = duel;
            }

            _lastExclusion = null;
            CanUndoLastDuel = true;

            ApplyPair(nextPair, next);
            await UpdateDuelCountAsync(cancellationToken);
        });
    }

    private async Task ExcludeAsync(Movie? movie, CancellationToken cancellationToken)
    {
        if (_pair is null || movie is null)
        {
            return;
        }

        var pair = _pair;

        await RunAsync(async () =>
        {
            soundPlayer.StopShowdown();
            soundPlayer.Play(SoundEffect.Exclusion);
            var animation = AnimateAsync(animator => animator.PlayExclusionAsync(movie.Id == pair.Left.Id ? DuelSide.Left : DuelSide.Right));
            var nextPair = await Task.Run(
                async () =>
                {
                    await duelService.SetExclusionAsync(movie.Id, MovieExclusion.NotSeen, cancellationToken);
                    return await duelService.ReplaceMovieAsync(pair, movie.Id, cancellationToken);
                },
                cancellationToken);
            var next = await PreparePairAsync(nextPair, cancellationToken);
            await animation;

            _lastExclusion = (movie, pair);
            CanUndoLastDuel = true;
            ShowMessage(TextFormat.Fill(Strings.Duel_MovieExcluded, movie.DisplayTitle));

            ApplyPair(nextPair, next);
            await UpdateDuelCountAsync(cancellationToken);
        });
    }

    private async Task ShowPairAsync(DuelPair? pair, CancellationToken cancellationToken) =>
        ApplyPair(pair, await PreparePairAsync(pair, cancellationToken));

    private async Task<(MovieCardViewModel Left, MovieCardViewModel Right)?> PreparePairAsync(
        DuelPair? pair,
        CancellationToken cancellationToken)
    {
        if (pair is null)
        {
            return null;
        }

        var leftPoster = posterImageLoader.LoadAsync(pair.Left, cancellationToken);
        var rightPoster = posterImageLoader.LoadAsync(pair.Right, cancellationToken);
        var ranking = await Task.Run(() => duelService.GetRankingAsync(cancellationToken), cancellationToken);
        _rankedMovieCount = ranking.Values.Count(entry => entry.IsRanked);

        var playersRanks = players.RankAmong(ranking.Values.Select(entry => entry.Movie));

        double? leftChance = pair.Left.DuelCount > 0 || pair.Right.DuelCount > 0
            ? EloCalculator.ExpectedScore(pair.Left.EloRating, pair.Right.EloRating)
            : null;

        return (
            new MovieCardViewModel(pair.Left, await leftPoster, CreateStats(ranking, playersRanks, pair.Left.Id, leftChance), ranking.GetValueOrDefault(pair.Left.Id)?.Rank),
            new MovieCardViewModel(pair.Right, await rightPoster, CreateStats(ranking, playersRanks, pair.Right.Id, 1 - leftChance), ranking.GetValueOrDefault(pair.Right.Id)?.Rank));
    }

    private void ApplyPair(DuelPair? pair, (MovieCardViewModel Left, MovieCardViewModel Right)? cards)
    {
        var isNewPair = pair is not null && (_shownPair != (pair.Left.Id, pair.Right.Id));
        _shownPair = pair is null ? null : (pair.Left.Id, pair.Right.Id);
        _pair = pair;
        _selectedSide = null;
        Showdown = cards is { } pairCards ? DuelShowdowns.From(pairCards.Left.Rank, pairCards.Right.Rank, _rankedMovieCount) : DuelShowdown.None;
        LeftMovie = cards?.Left;
        RightMovie = cards?.Right;
        UpdateHighlights();
        PlayShowdownSound(isNewPair);
    }

    private void PlayShowdownSound(bool isNewPair)
    {
        if (!HasShowdown)
        {
            soundPlayer.StopShowdown();
        }
        else if (isNewPair)
        {
            soundPlayer.Play(Showdown switch
            {
                DuelShowdown.Top10 => SoundEffect.ShowdownTop10,
                DuelShowdown.Top20 => SoundEffect.ShowdownTop20,
                DuelShowdown.Top50 => SoundEffect.ShowdownTop50,
                _ => SoundEffect.ShowdownTop100,
            });
        }
    }

    private async Task UpdateDuelCountAsync(CancellationToken cancellationToken)
    {
        var count = await duelService.CountDecidedAsync(cancellationToken);
        IsBeginner = count == 0;
        DuelCountMessage = count == 0
            ? Strings.Duel_NoDuelYet
            : TextFormat.Count(count, Strings.Count_Duels_One, Strings.Count_Duels_Other);

        var entries = (await duelService.GetRankingAsync(cancellationToken)).Values.ToList();
        var playing = entries.Where(entry => !entry.IsExcluded).ToList();
        var excluded = entries.Count - playing.Count;
        RankedCount = playing.Count(entry => entry.Movie.DuelCount > 0);
        StableCount = playing.Count(entry => entry.Movie.DuelCount >= EloCalculator.PlacementDuelCount);
        ReliableCount = playing.Count(entry => entry.Movie.DuelCount >= EloCalculator.EstablishedDuelCount);
        PlayableCount = Math.Max(1, playing.Count);
        RankedText = TextFormat.Count(RankedCount, Strings.Count_Ranked_One, Strings.Count_Ranked_Other);
        StableText = TextFormat.Count(StableCount, Strings.Count_Stable_One, Strings.Count_Stable_Other);
        ReliableText = TextFormat.Count(ReliableCount, Strings.Count_Reliable_One, Strings.Count_Reliable_Other);
        LibraryTotalText = TextFormat.Fill(
            Strings.Duel_LibraryTotal,
            TextFormat.Count(playing.Count, Strings.Count_Movies_One, Strings.Count_Movies_Other),
            TextFormat.Count(excluded, Strings.Count_Excluded_One, Strings.Count_Excluded_Other));
        IsLibraryProgressReady = true;
    }

    private async Task RunAsync(Func<Task> action)
    {
        IsWorking = true;
        ErrorMessage = string.Empty;

        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            ErrorMessage = TextFormat.Fill(Strings.Common_Error, exception.Message);
            ShowMessage(ErrorMessage);
        }
        finally
        {
            IsWorking = false;
        }
    }

    private Task AnimateAsync(Func<IDuelAnimator, Task> play) =>
        settings.Animations && Animator is { } animator ? play(animator) : Task.CompletedTask;

    private void ShowMessage(string message)
    {
        LastDuel = null;
        LastResultMessage = message;
    }

    private static DuelResultViewModel CreateResult(
        DuelResult result,
        IReadOnlyDictionary<long, RankingEntry> before,
        IReadOnlyDictionary<long, RankingEntry> after)
    {
        var leftWins = result.Outcome == DuelOutcome.LeftWins;
        var left = CreateSide(result.Pair.Left, leftWins, result.LeftEloAfter, result.LeftEloChange, before, after);
        var right = CreateSide(result.Pair.Right, !leftWins, result.RightEloAfter, result.RightEloChange, before, after);

        return leftWins ? new DuelResultViewModel(left, right) : new DuelResultViewModel(right, left);
    }

    private static DuelResultSideViewModel CreateSide(
        Movie movie,
        bool isWinner,
        double eloAfter,
        double eloChange,
        IReadOnlyDictionary<long, RankingEntry> before,
        IReadOnlyDictionary<long, RankingEntry> after)
    {
        var updated = after.GetValueOrDefault(movie.Id);
        var winCount = updated?.Movie.WinCount ?? movie.WinCount + (isWinner ? 1 : 0);
        var lossCount = updated?.LossCount ?? movie.DuelCount - movie.WinCount + (isWinner ? 0 : 1);

        return new DuelResultSideViewModel(
            movie.DisplayTitle,
            isWinner,
            before.GetValueOrDefault(movie.Id)?.Rank,
            updated?.Rank,
            eloAfter,
            eloChange,
            winCount,
            lossCount);
    }

    private static MovieStatsViewModel? CreateStats(
        IReadOnlyDictionary<long, RankingEntry> ranking,
        IReadOnlyDictionary<long, PlayerRank> playersRanks,
        long movieId,
        double? winChance) =>
        ranking.GetValueOrDefault(movieId) is { } entry
            ? new MovieStatsViewModel(entry, winChance, playersRanks.GetValueOrDefault(movieId))
            : null;
}

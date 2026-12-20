using System.Globalization;
using Cinelo.Core.Duels;
using Cinelo.Core.Movies;
using Cinelo.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class DuelViewModel(IDuelService duelService, IPosterImageLoader posterImageLoader) : ObservableObject
{
    private DuelPair? _pair;
    private (Movie Movie, DuelPair Pair)? _lastExclusion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDuel))]
    [NotifyCanExecuteChangedFor(nameof(ChooseLeftCommand), nameof(ChooseRightCommand), nameof(SkipCommand), nameof(ExcludeLeftCommand), nameof(ExcludeRightCommand), nameof(SelectLeftCommand), nameof(SelectRightCommand), nameof(ConfirmSelectionCommand))]
    public partial MovieCardViewModel? LeftMovie { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDuel))]
    [NotifyCanExecuteChangedFor(nameof(ChooseLeftCommand), nameof(ChooseRightCommand), nameof(SkipCommand), nameof(ExcludeLeftCommand), nameof(ExcludeRightCommand), nameof(SelectLeftCommand), nameof(SelectRightCommand), nameof(ConfirmSelectionCommand))]
    public partial MovieCardViewModel? RightMovie { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChooseLeftCommand), nameof(ChooseRightCommand), nameof(SkipCommand), nameof(ExcludeLeftCommand), nameof(ExcludeRightCommand), nameof(SelectLeftCommand), nameof(SelectRightCommand), nameof(ConfirmSelectionCommand), nameof(UndoCommand))]
    public partial bool IsWorking { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    public partial bool CanUndoLastDuel { get; set; }

    [ObservableProperty]
    public partial string LastResultMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DuelCountMessage { get; set; } = string.Empty;

    public bool HasDuel => LeftMovie is not null && RightMovie is not null;

    public async Task LoadNextAsync(CancellationToken cancellationToken = default)
    {
        await RunAsync(async () =>
        {
            await ShowPairAsync(await duelService.GetNextPairAsync(cancellationToken), cancellationToken);
            await UpdateDuelCountAsync(cancellationToken);
        });
    }

    private bool CanChoose() => HasDuel && !IsWorking;

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ChooseLeftAsync(CancellationToken cancellationToken) => RecordAsync(DuelOutcome.LeftWins, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ChooseRightAsync(CancellationToken cancellationToken) => RecordAsync(DuelOutcome.RightWins, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task SkipAsync(CancellationToken cancellationToken) => RecordAsync(DuelOutcome.Skipped, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private void SelectLeft() => Select(LeftMovie, RightMovie);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private void SelectRight() => Select(RightMovie, LeftMovie);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ConfirmSelectionAsync(CancellationToken cancellationToken)
    {
        if (LeftMovie?.Highlight == CardHighlight.Selected)
        {
            return RecordAsync(DuelOutcome.LeftWins, cancellationToken);
        }

        if (RightMovie?.Highlight == CardHighlight.Selected)
        {
            return RecordAsync(DuelOutcome.RightWins, cancellationToken);
        }

        return Task.CompletedTask;
    }

    [RelayCommand]
    private void ClearSelection()
    {
        LeftMovie?.Highlight = CardHighlight.None;
        RightMovie?.Highlight = CardHighlight.None;
    }

    private static void Select(MovieCardViewModel? selected, MovieCardViewModel? other)
    {
        if (selected is null || other is null)
        {
            return;
        }

        selected.Highlight = CardHighlight.Selected;
        other.Highlight = CardHighlight.Dimmed;
    }

    private bool CanUndo() => CanUndoLastDuel && !IsWorking;

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ExcludeLeftAsync(MovieExclusion exclusion, CancellationToken cancellationToken) =>
        ExcludeAsync(_pair?.Left, exclusion, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private Task ExcludeRightAsync(MovieExclusion exclusion, CancellationToken cancellationToken) =>
        ExcludeAsync(_pair?.Right, exclusion, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private async Task UndoAsync(CancellationToken cancellationToken)
    {
        if (_lastExclusion is { } exclusion)
        {
            await RunAsync(async () =>
            {
                await duelService.SetExclusionAsync(exclusion.Movie.Id, null, cancellationToken);
                _lastExclusion = null;
                CanUndoLastDuel = false;
                LastResultMessage = $"{exclusion.Movie.Title} réintégré";
                await ShowPairAsync(await duelService.RefreshPairAsync(exclusion.Pair, cancellationToken), cancellationToken);
            });
            return;
        }

        await RunAsync(async () =>
        {
            var pair = await duelService.UndoLastAsync(cancellationToken);
            CanUndoLastDuel = false;
            LastResultMessage = "Dernier choix annulé";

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

        await RunAsync(async () =>
        {
            var result = await duelService.RecordAsync(_pair, outcome, cancellationToken);
            LastResultMessage = FormatResult(result);
            _lastExclusion = null;
            CanUndoLastDuel = true;

            await ShowPairAsync(await duelService.GetNextPairAsync(cancellationToken), cancellationToken);
            await UpdateDuelCountAsync(cancellationToken);
        });
    }

    private async Task ExcludeAsync(Movie? movie, MovieExclusion exclusion, CancellationToken cancellationToken)
    {
        if (_pair is null || movie is null)
        {
            return;
        }

        var pair = _pair;

        await RunAsync(async () =>
        {
            await duelService.SetExclusionAsync(movie.Id, exclusion, cancellationToken);
            _lastExclusion = (movie, pair);
            CanUndoLastDuel = true;
            LastResultMessage = exclusion == MovieExclusion.NotSeen
                ? $"{movie.Title} écarté : pas encore vu"
                : $"{movie.Title} écarté : sans intérêt pour le classement";

            await ShowPairAsync(await duelService.GetNextPairAsync(cancellationToken), cancellationToken);
        });
    }

    private async Task ShowPairAsync(DuelPair? pair, CancellationToken cancellationToken)
    {
        _pair = pair;

        if (pair is null)
        {
            LeftMovie = null;
            RightMovie = null;
            return;
        }

        var leftPoster = posterImageLoader.LoadAsync(pair.Left, cancellationToken);
        var rightPoster = posterImageLoader.LoadAsync(pair.Right, cancellationToken);

        LeftMovie = new MovieCardViewModel(pair.Left, await leftPoster);
        RightMovie = new MovieCardViewModel(pair.Right, await rightPoster);
    }

    private async Task UpdateDuelCountAsync(CancellationToken cancellationToken)
    {
        var count = await duelService.CountDecidedAsync(cancellationToken);
        DuelCountMessage = count switch
        {
            0 => "Aucun duel pour l'instant",
            1 => "1 duel",
            _ => string.Create(CultureInfo.GetCultureInfo("fr-FR"), $"{count:N0} duels"),
        };
    }

    private async Task RunAsync(Func<Task> action)
    {
        IsWorking = true;

        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            LastResultMessage = $"Erreur : {exception.Message}";
        }
        finally
        {
            IsWorking = false;
        }
    }

    private static string FormatResult(DuelResult result)
    {
        if (result.Outcome == DuelOutcome.Skipped)
        {
            return "Duel passé";
        }

        var (winner, winnerElo, winnerChange, loser, loserElo, loserChange) = result.Outcome == DuelOutcome.LeftWins
            ? (result.Pair.Left, result.LeftEloAfter, result.LeftEloChange, result.Pair.Right, result.RightEloAfter, result.RightEloChange)
            : (result.Pair.Right, result.RightEloAfter, result.RightEloChange, result.Pair.Left, result.LeftEloAfter, result.LeftEloChange);

        return $"{winner.Title} {winnerElo:0} ({FormatChange(winnerChange)})  ·  {loser.Title} {loserElo:0} ({FormatChange(loserChange)})";
    }

    private static string FormatChange(double change)
    {
        var rounded = Math.Round(change);
        return rounded >= 0
            ? string.Create(CultureInfo.InvariantCulture, $"+{rounded:0}")
            : string.Create(CultureInfo.InvariantCulture, $"−{Math.Abs(rounded):0}");
    }
}

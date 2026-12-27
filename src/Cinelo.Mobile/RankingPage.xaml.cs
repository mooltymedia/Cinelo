using System.ComponentModel;
using Cinelo.Core.Localization;
using Cinelo.Services;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public partial class RankingPage : ContentPage
{
    private readonly MobileSync _sync;
    private RankingRowViewModel? _selected;
    private bool _isOutdated;

    public RankingPage(RankingViewModel ranking, MobileSync sync)
    {
        _sync = sync;
        Ranking = ranking;
        InitializeComponent();
        BindingContext = ranking;
        ranking.PropertyChanged += OnRankingPropertyChanged;
        UpdateTabs();
    }

    public RankingViewModel Ranking { get; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _sync.Applied += OnRemoteChangesApplied;
        try
        {
            await Ranking.LoadCommand.ExecuteAsync(null);
            UpdateEmptyMessage();
        }
        catch (Exception exception)
        {
            ShowMessage(TextFormat.Fill(Strings.Common_Error, exception.Message));
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _sync.Applied -= OnRemoteChangesApplied;
    }

    private async void OnRemoteChangesApplied(object? sender, EventArgs e)
    {
        _isOutdated = SheetLayer.IsVisible;
        if (!_isOutdated)
        {
            await Ranking.RefreshAsync();
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if (!SheetLayer.IsVisible)
        {
            return base.OnBackButtonPressed();
        }

        _ = CloseSheetAsync();
        return true;
    }

    private void OnRankingPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RankingViewModel.View):
                UpdateTabs();
                UpdateEmptyMessage();
                ScrollToTop();
                break;
            case nameof(RankingViewModel.IsEmpty):
            case nameof(RankingViewModel.EmptyMessage):
            case nameof(RankingViewModel.ErrorMessage):
                UpdateEmptyMessage();
                break;
        }
    }

    private void ScrollToTop()
    {
        if (Ranking.Rows.Count > 0)
        {
            Movies.ScrollTo(0, position: ScrollToPosition.Start, animate: false);
        }
    }

    private void UpdateTabs()
    {
        SetTab(RankedTab, RankedLabel, Ranking.IsRankedView);
        SetTab(UnrankedTab, UnrankedLabel, Ranking.IsUnrankedView);
        SetTab(ExcludedTab, ExcludedLabel, Ranking.IsExcludedView);
    }

    private static void SetTab(Border tab, Label label, bool isSelected)
    {
        tab.BackgroundColor = isSelected ? Color.FromArgb("#E5A00D") : Colors.Transparent;
        label.TextColor = isSelected ? Color.FromArgb("#0F0F12") : Color.FromArgb("#9A9AA8");
    }

    private void UpdateEmptyMessage()
    {
        if (Ranking.ErrorMessage.Length > 0)
        {
            ShowMessage(Ranking.ErrorMessage);
            return;
        }

        EmptyLabel.IsVisible = Ranking.IsEmpty;
        EmptyLabel.Text = Ranking.IsExcludedView && Ranking.SearchText.Trim().Length == 0
            ? MobileTexts.NoExcludedMovie
            : Ranking.EmptyMessage;
    }

    private void ShowMessage(string message)
    {
        EmptyLabel.Text = message;
        EmptyLabel.IsVisible = true;
    }

    private void OnRankedTapped(object? sender, TappedEventArgs e) => Ranking.View = RankingView.Ranked;

    private void OnUnrankedTapped(object? sender, TappedEventArgs e) => Ranking.View = RankingView.Unranked;

    private void OnExcludedTapped(object? sender, TappedEventArgs e) => Ranking.View = RankingView.Excluded;

    private async void OnBackTapped(object? sender, TappedEventArgs e) => await Navigation.PopModalAsync();

    private async void OnRowSelected(object? sender, RankingRowViewModel row)
    {
        if (SheetLayer.IsVisible)
        {
            return;
        }

        _selected = row;
        await Search.HideSoftInputAsync(CancellationToken.None);
        SheetPoster.Source = PosterImageLoader.Load(row.Poster);
        SheetPosterTitle.Text = row.Title;
        SheetPosterTitle.IsVisible = SheetPoster.Source is null;
        SheetRank.IsVisible = row.Entry.IsRanked;
        SheetRank.Text = row.Entry.Rank is { } rank ? TextFormat.Ordinal(rank) : string.Empty;
        SheetRank.TextColor = MedalStyle.From(row.Tier)?.TextColor ?? Color.FromArgb("#E5A00D");
        SheetTitle.Text = row.Title;
        SheetDetails.Text = row.Details;
        SheetFigures.IsVisible = row.Entry.IsRanked;
        SheetElo.Text = row.EloText;
        SheetRate.Text = row.WinRateText;
        SheetRecord.Text = row.RecordText;
        SheetAction.Text = row.IsExcluded ? Strings.Ranking_RestoreToDuels : Strings.Ranking_Exclude;
        SheetAudience.IsVisible = Ranking.ShowAudienceOptions;
        SheetAudience.Text = row.IsForChildren ? Strings.Ranking_MarkNotForChildren : Strings.Ranking_MarkForChildren;
        Sheet.TranslationY = 420;
        SheetLayer.IsVisible = true;
        await Task.WhenAll(Shade.FadeToAsync(1, 180), Sheet.TranslateToAsync(0, 0, 240, Easing.CubicOut));
    }

    private async Task CloseSheetAsync()
    {
        await Task.WhenAll(Shade.FadeToAsync(0, 160), Sheet.TranslateToAsync(0, Sheet.Height, 180, Easing.CubicIn));
        SheetLayer.IsVisible = false;
        if (_isOutdated)
        {
            _isOutdated = false;
            await Ranking.RefreshAsync();
        }
    }

    private async void OnShadeTapped(object? sender, TappedEventArgs e) => await CloseSheetAsync();

    private async void OnSheetCloseClicked(object? sender, EventArgs e) => await CloseSheetAsync();

    private async void OnSheetAudienceClicked(object? sender, EventArgs e)
    {
        var row = _selected;
        await CloseSheetAsync();
        await (row is { IsForChildren: true } ? Ranking.MarkNotForChildrenCommand : Ranking.MarkForChildrenCommand).ExecuteAsync(row);
    }

    private async void OnSheetActionClicked(object? sender, EventArgs e)
    {
        var row = _selected;
        await CloseSheetAsync();
        await (row is { IsExcluded: true } ? Ranking.RestoreCommand : Ranking.ExcludeCommand).ExecuteAsync(row);
        UpdateEmptyMessage();
    }
}

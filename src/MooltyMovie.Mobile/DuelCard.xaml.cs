using System.Windows.Input;
using MooltyMovie.Core.Localization;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Mobile;

public partial class DuelCard : ContentView
{
    public static readonly BindableProperty ChooseCommandProperty =
        BindableProperty.Create(nameof(ChooseCommand), typeof(ICommand), typeof(DuelCard));

    public static readonly BindableProperty ExcludeCommandProperty =
        BindableProperty.Create(nameof(ExcludeCommand), typeof(ICommand), typeof(DuelCard));

    private const double PosterWidthStep = 8;

    private long? _movieId;
    private double _posterWidth;
    private bool _isMirrored;

    public DuelCard()
    {
        InitializeComponent();
    }

    public ICommand? ChooseCommand
    {
        get => (ICommand?)GetValue(ChooseCommandProperty);
        set => SetValue(ChooseCommandProperty, value);
    }

    public ICommand? ExcludeCommand
    {
        get => (ICommand?)GetValue(ExcludeCommandProperty);
        set => SetValue(ExcludeCommandProperty, value);
    }

    public bool IsMirrored
    {
        get => _isMirrored;
        set
        {
            _isMirrored = value;
            CardGrid.ColumnDefinitions = value
                ? [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)]
                : [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)];
            Grid.SetColumn(PosterHost, value ? 1 : 0);
            Grid.SetColumn(Side, value ? 0 : 1);
            foreach (var label in new[] { RankLabel, TitleLabel, YearLabel, RecordLabel, EloLabel, OutcomeRank, OutcomeMove, OutcomeChange })
            {
                label.HorizontalTextAlignment = value ? TextAlignment.End : TextAlignment.Start;
            }

            UndefeatedPill.HorizontalOptions = ExcludeChip.HorizontalOptions = value ? LayoutOptions.End : LayoutOptions.Start;
        }
    }

    private double Direction => _isMirrored ? 1 : -1;

    public async Task CelebrateAsync()
    {
        await Task.WhenAll(
            PosterHost.ScaleToAsync(1.02, 220, Easing.CubicOut),
            WinnerFrame.FadeToAsync(1, 80),
            WinnerGlow.FadeToAsync(0.75, 260, Easing.CubicOut));
        await Task.Delay(420);
        await Task.WhenAll(
            PosterHost.FadeToAsync(0, 200, Easing.CubicIn),
            Side.FadeToAsync(0, 200));
    }

    public Task LoseAsync() => Task.WhenAll(
        PosterHost.FadeToAsync(0.25, 260, Easing.CubicOut),
        PosterHost.ScaleToAsync(0.92, 260, Easing.CubicOut));

    public Task LeaveAsync() => Task.WhenAll(
        PosterHost.TranslateToAsync(Direction * 90, 0, 220, Easing.CubicIn),
        PosterHost.FadeToAsync(0, 220),
        Side.FadeToAsync(0, 160));

    public void Restore()
    {
        PosterHost.CancelAnimations();
        Side.CancelAnimations();
        Outcome.Opacity = 0;
        Info.Opacity = 1;
        WinnerFrame.Opacity = 0;
        WinnerGlow.Opacity = 0;
        PosterHost.TranslationX = 0;
        PosterHost.Scale = 1;
        PosterHost.Opacity = 1;
        Side.Opacity = 1;
    }

    public void ShowOutcome(DuelResultSideViewModel result)
    {
        OutcomeRank.Text = result.RankText;
        OutcomeRank.TextColor = result.IsWinner ? Color.FromArgb("#FFC93C") : Color.FromArgb("#9BA9BB");
        OutcomeMove.Text = result.RankMoveText;
        OutcomeMove.TextColor = result.IsRankUp ? Color.FromArgb("#6CCB8B") : result.IsRankDown ? Color.FromArgb("#E06C6C") : Color.FromArgb("#9BA9BB");
        OutcomeChange.Text = $"{Strings.Stats_Elo} {result.EloText} ({result.ChangeText})";
        _ = Info.FadeToAsync(0, 120);
        _ = Outcome.FadeToAsync(1, 180);
    }

    protected override async void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        if (BindingContext is not MovieCardViewModel card)
        {
            return;
        }

        HaloInner.Color = card.Glow.WithAlpha(0.55f);
        HaloOuter.Color = card.Glow.WithAlpha(0f);
        var isNewMovie = _movieId != card.Movie.Id;
        _movieId = card.Movie.Id;
        Restore();
        if (!isNewMovie)
        {
            return;
        }

        PosterHost.Opacity = 0;
        PosterHost.Scale = 0.94;
        PosterHost.TranslationX = Direction * 50;
        Side.Opacity = 0;
        await Task.WhenAll(
            PosterHost.FadeToAsync(1, 240),
            PosterHost.ScaleToAsync(1, 320, Easing.CubicOut),
            PosterHost.TranslateToAsync(0, 0, 320, Easing.CubicOut),
            Side.FadeToAsync(1, 320));
    }

    private static void SpreadAround(BoxView glow, double posterWidth, double ratio)
    {
        var size = Math.Round(posterWidth * 1.5 * ratio / 24) * 24;
        glow.WidthRequest = size;
        glow.HeightRequest = size;
        glow.Margin = new Thickness((posterWidth - size) / 2, ((posterWidth * 1.5) - size) / 2);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width > 0 && height > 0)
        {
            var posterWidth = Math.Floor(Math.Min(height * 2 / 3, width * 0.6) / PosterWidthStep) * PosterWidthStep;
            PosterFrame.WidthRequest = posterWidth;
            PosterFrame.HeightRequest = posterWidth * 1.5;
            WinnerFrame.WidthRequest = posterWidth + 8;
            WinnerFrame.HeightRequest = (posterWidth * 1.5) + 8;
            SpreadAround(Halo, posterWidth, 1.32);
            SpreadAround(WinnerGlow, posterWidth, 1.22);
            if (posterWidth != _posterWidth)
            {
                _posterWidth = posterWidth;
                Dispatcher.Dispatch(MeasurePosterAgain);
            }
        }
    }

    private void MeasurePosterAgain()
    {
        foreach (var view in new IView[] { Halo, WinnerGlow, WinnerFrame, PosterFrame })
        {
            view.InvalidateMeasure();
        }
    }
}

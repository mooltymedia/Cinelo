using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Cinelo.ViewModels;

namespace Cinelo.Views;

public partial class MainWindow : Window, IDuelAnimator
{
    private const int ChoiceDuration = 480;
    private const int SkipDuration = 280;
    private const int ExclusionDuration = 340;

    private readonly MainViewModel _viewModel;
    private readonly CardVisual _left;
    private readonly CardVisual _right;
    private readonly ScaleTransform _vsScale = new();
    private readonly TranslateTransform _stripTranslate = new();
    private readonly Color _glowColor;
    private long? _leftMovieId;
    private long? _rightMovieId;
    private bool _vsHidden;
    private bool _vsShown;

    public MainWindow(MainViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _glowColor = ((SolidColorBrush)FindResource("AccentBrush")).Color;
        _left = new CardVisual(LeftCard, LeftInfo, LeftExclude, -1);
        _right = new CardVisual(RightCard, RightInfo, RightExclude, 1);

        VsText.RenderTransformOrigin = new Point(0.5, 0.5);
        VsText.RenderTransform = _vsScale;
        LastDuelStrip.RenderTransform = _stripTranslate;

        viewModel.Duel.Animator = this;
        viewModel.Duel.PropertyChanged += OnDuelPropertyChanged;
    }

    private bool AnimationsEnabled => _viewModel.Duel.AnimationsEnabled;

    public Task PlayChoiceAsync(DuelSide winner)
    {
        var (winning, losing) = winner == DuelSide.Left ? (_left, _right) : (_right, _left);

        var glow = new DropShadowEffect { Color = _glowColor, ShadowDepth = 0, BlurRadius = 0, Opacity = 0 };
        winning.Card.Effect = glow;
        Animate(glow, DropShadowEffect.BlurRadiusProperty, 55, 320, Ease.Out);
        Animate(glow, DropShadowEffect.OpacityProperty, 1, 220, Ease.Out);
        Animate(winning.Scale, ScaleTransform.ScaleXProperty, 1.07, 380, Ease.Back);
        Animate(winning.Scale, ScaleTransform.ScaleYProperty, 1.07, 380, Ease.Back);
        Animate(winning.Translate, TranslateTransform.YProperty, -12, 380, Ease.Back);

        Animate(losing.Card, OpacityProperty, 0.12, 360, Ease.In);
        Animate(losing.Scale, ScaleTransform.ScaleXProperty, 0.86, 360, Ease.In);
        Animate(losing.Scale, ScaleTransform.ScaleYProperty, 0.86, 360, Ease.In);
        Animate(losing.Rotate, RotateTransform.AngleProperty, 7 * losing.Direction, 360, Ease.In);
        Animate(losing.Translate, TranslateTransform.YProperty, 40, 360, Ease.In);
        FadeDetails(losing, 0, 200);

        HideVs(260);
        winning.NeedsEntrance = true;
        losing.NeedsEntrance = true;

        return Task.Delay(ChoiceDuration);
    }

    public Task PlaySkipAsync()
    {
        foreach (var side in new[] { _left, _right })
        {
            Animate(side.Card, OpacityProperty, 0, 240, Ease.In);
            Animate(side.Translate, TranslateTransform.YProperty, 36, 240, Ease.In);
            Animate(side.Scale, ScaleTransform.ScaleXProperty, 0.94, 240, Ease.In);
            Animate(side.Scale, ScaleTransform.ScaleYProperty, 0.94, 240, Ease.In);
            FadeDetails(side, 0, 180);
            side.NeedsEntrance = true;
        }

        HideVs(200);
        return Task.Delay(SkipDuration);
    }

    public Task PlayExclusionAsync(DuelSide side)
    {
        var card = side == DuelSide.Left ? _left : _right;

        Animate(card.Card, OpacityProperty, 0, 300, Ease.In);
        Animate(card.Scale, ScaleTransform.ScaleXProperty, 0.6, 300, Ease.In);
        Animate(card.Scale, ScaleTransform.ScaleYProperty, 0.6, 300, Ease.In);
        Animate(card.Rotate, RotateTransform.AngleProperty, 14 * card.Direction, 300, Ease.In);
        Animate(card.Translate, TranslateTransform.XProperty, 70 * card.Direction, 300, Ease.In);
        FadeDetails(card, 0, 200);
        card.NeedsEntrance = true;

        return Task.Delay(ExclusionDuration);
    }

    private void OnDuelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(DuelViewModel.LeftMovie):
                OnMovieChanged(_left, _viewModel.Duel.LeftMovie?.Movie.Id, ref _leftMovieId, 0);
                break;
            case nameof(DuelViewModel.RightMovie):
                OnMovieChanged(_right, _viewModel.Duel.RightMovie?.Movie.Id, ref _rightMovieId, 90);
                break;
            case nameof(DuelViewModel.LastDuel):
            case nameof(DuelViewModel.LastResultMessage):
                if (AnimationsEnabled && _viewModel.Duel.HasLastAction)
                {
                    Animate(LastDuelStrip, OpacityProperty, 1, 380, Ease.Out, 120, 0);
                    Animate(_stripTranslate, TranslateTransform.YProperty, 0, 420, Ease.Back, 120, 18);
                }

                break;
        }
    }

    private void OnMovieChanged(CardVisual card, long? movieId, ref long? currentMovieId, int delay)
    {
        var changed = movieId != currentMovieId;
        currentMovieId = movieId;

        if (!AnimationsEnabled)
        {
            card.Reset();
            ResetVs();
            return;
        }

        if (movieId is null || (!changed && !card.NeedsEntrance))
        {
            return;
        }

        PlayEntrance(card, delay);

        if (_vsHidden || !_vsShown)
        {
            PopVs();
        }
    }

    private static void PlayEntrance(CardVisual card, int delay)
    {
        card.NeedsEntrance = false;
        card.Card.Effect = null;

        Animate(card.Card, OpacityProperty, 1, 420, Ease.Out, delay, 0);
        Animate(card.Scale, ScaleTransform.ScaleXProperty, 1, 520, Ease.Back, delay, 0.82);
        Animate(card.Scale, ScaleTransform.ScaleYProperty, 1, 520, Ease.Back, delay, 0.82);
        Animate(card.Rotate, RotateTransform.AngleProperty, 0, 520, Ease.Out, delay, -8 * card.Direction);
        Animate(card.Translate, TranslateTransform.XProperty, 0, 520, Ease.Out, delay, 90 * card.Direction);
        Animate(card.Translate, TranslateTransform.YProperty, 0, 520, Ease.Out, delay, 0);

        Animate(card.Info, OpacityProperty, 1, 360, Ease.Out, delay + 160, 0);
        Animate(card.InfoTranslate, TranslateTransform.YProperty, 0, 420, Ease.Out, delay + 160, 18);
        Animate(card.Exclude, OpacityProperty, 1, 320, Ease.Out, delay + 260, 0);
    }

    private void HideVs(int duration)
    {
        _vsHidden = true;
        Animate(VsText, OpacityProperty, 0, duration, Ease.In);
        Animate(_vsScale, ScaleTransform.ScaleXProperty, 0.4, duration, Ease.In);
        Animate(_vsScale, ScaleTransform.ScaleYProperty, 0.4, duration, Ease.In);
    }

    private void PopVs()
    {
        _vsHidden = false;
        _vsShown = true;
        var spring = new ElasticEase { Oscillations = 2, Springiness = 5, EasingMode = EasingMode.EaseOut };
        Animate(VsText, OpacityProperty, 1, 200, Ease.Out, 220, 0);
        Animate(_vsScale, ScaleTransform.ScaleXProperty, 1, 900, spring, 220, 0.2);
        Animate(_vsScale, ScaleTransform.ScaleYProperty, 1, 900, spring, 220, 0.2);
    }

    private void ResetVs()
    {
        _vsHidden = false;
        VsText.BeginAnimation(OpacityProperty, null);
        _vsScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _vsScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        LastDuelStrip.BeginAnimation(OpacityProperty, null);
        _stripTranslate.BeginAnimation(TranslateTransform.YProperty, null);
    }

    private static void FadeDetails(CardVisual card, double opacity, int duration)
    {
        Animate(card.Info, OpacityProperty, opacity, duration, Ease.In);
        Animate(card.Exclude, OpacityProperty, opacity, duration, Ease.In);
    }

    private static void Animate(
        IAnimatable target,
        DependencyProperty property,
        double to,
        int duration,
        IEasingFunction easing,
        int delay = 0,
        double? from = null)
    {
        var animation = new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(duration),
            BeginTime = TimeSpan.FromMilliseconds(delay),
            EasingFunction = easing,
        };

        if (from is { } start)
        {
            animation.From = start;
        }

        target.BeginAnimation(property, animation);
    }

    private void OnLeftCardMouseEnter(object sender, MouseEventArgs e) => _viewModel.Duel.PreviewSide(DuelSide.Left);

    private void OnRightCardMouseEnter(object sender, MouseEventArgs e) => _viewModel.Duel.PreviewSide(DuelSide.Right);

    private void OnCardMouseLeave(object sender, MouseEventArgs e) => _viewModel.Duel.PreviewSide(null);

    private static class Ease
    {
        public static readonly IEasingFunction Out = new CubicEase { EasingMode = EasingMode.EaseOut };
        public static readonly IEasingFunction In = new CubicEase { EasingMode = EasingMode.EaseIn };
        public static readonly IEasingFunction Back = new BackEase { Amplitude = 0.45, EasingMode = EasingMode.EaseOut };
    }

    private sealed class CardVisual
    {
        public CardVisual(UIElement card, UIElement info, UIElement exclude, int direction)
        {
            Card = card;
            Info = info;
            Exclude = exclude;
            Direction = direction;

            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.RenderTransform = new TransformGroup { Children = { Scale, Rotate, Translate } };
            info.RenderTransform = InfoTranslate;
        }

        public UIElement Card { get; }

        public UIElement Info { get; }

        public UIElement Exclude { get; }

        public int Direction { get; }

        public ScaleTransform Scale { get; } = new();

        public RotateTransform Rotate { get; } = new();

        public TranslateTransform Translate { get; } = new();

        public TranslateTransform InfoTranslate { get; } = new();

        public bool NeedsEntrance { get; set; }

        public void Reset()
        {
            NeedsEntrance = false;
            Card.Effect = null;
            Card.BeginAnimation(OpacityProperty, null);
            Info.BeginAnimation(OpacityProperty, null);
            Exclude.BeginAnimation(OpacityProperty, null);
            Scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            Scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            Rotate.BeginAnimation(RotateTransform.AngleProperty, null);
            Translate.BeginAnimation(TranslateTransform.XProperty, null);
            Translate.BeginAnimation(TranslateTransform.YProperty, null);
            InfoTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        }
    }
}

using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Cinelo.ViewModels;

namespace Cinelo.Views;

public partial class MainWindow : Window, IDuelAnimator
{
    private const int ChoiceDuration = 720;
    private const int SkipDuration = 280;
    private const int ExclusionDuration = 340;
    private const int ParticleCount = 46;

    private static readonly Color[] ParticleColors =
    [
        Color.FromRgb(0xFF, 0xC4, 0x3D),
        Color.FromRgb(0xFF, 0xE0, 0x8A),
        Color.FromRgb(0xFF, 0xF6, 0xDC),
        Color.FromRgb(0xF0, 0x9A, 0x1A),
        Colors.White,
    ];

    private readonly MainViewModel _viewModel;
    private readonly CardVisual _left;
    private readonly CardVisual _right;
    private readonly ScaleTransform _vsScale = new();
    private readonly TranslateTransform _stripTranslate = new();
    private readonly TranslateTransform _shake = new();
    private readonly Color _glowColor;
    private readonly Random _random = new();
    private long? _leftMovieId;
    private long? _rightMovieId;
    private bool _vsHidden;
    private bool _vsShown;
    private bool _playing;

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
        ContentRoot.RenderTransform = _shake;

        viewModel.Duel.Animator = this;
        viewModel.Duel.PropertyChanged += OnDuelPropertyChanged;
    }

    private bool AnimationsEnabled => _viewModel.Duel.AnimationsEnabled;

    public Task PlayChoiceAsync(DuelSide winner)
    {
        _playing = true;
        var (winning, losing) = winner == DuelSide.Left ? (_left, _right) : (_right, _left);

        var glow = new DropShadowEffect { Color = _glowColor, ShadowDepth = 0, BlurRadius = 10, Opacity = 0.6 };
        winning.Card.Effect = glow;
        Animate(glow, DropShadowEffect.BlurRadiusProperty, 80, 360, Ease.Out, 90);
        Animate(glow, DropShadowEffect.OpacityProperty, 1, 200, Ease.Out, 90);

        Pulse(winning.Scale, ScaleTransform.ScaleXProperty);
        Pulse(winning.Scale, ScaleTransform.ScaleYProperty);
        Animate(winning.Translate, TranslateTransform.YProperty, -16, 420, Ease.Back, 90);
        Animate(winning.HighlightScale, ScaleTransform.ScaleXProperty, 1, 200, Ease.Out);
        Animate(winning.HighlightScale, ScaleTransform.ScaleYProperty, 1, 200, Ease.Out);
        Animate(winning.HighlightTranslate, TranslateTransform.YProperty, 0, 200, Ease.Out);
        Animate(winning.Card, OpacityProperty, 1, 120, Ease.Out);
        Animate(winning.Info, OpacityProperty, 1, 120, Ease.Out);

        Animate(losing.Card, OpacityProperty, 0.12, 380, Ease.In, 60);
        Animate(losing.Scale, ScaleTransform.ScaleXProperty, 0.84, 380, Ease.In, 60);
        Animate(losing.Scale, ScaleTransform.ScaleYProperty, 0.84, 380, Ease.In, 60);
        Animate(losing.Rotate, RotateTransform.AngleProperty, 8 * losing.Direction, 380, Ease.In, 60);
        Animate(losing.Translate, TranslateTransform.YProperty, 46, 380, Ease.In, 60);
        losing.Card.Effect = null;
        FadeDetails(losing, 0, 200);

        var center = winning.Card.TranslatePoint(
            new Point(winning.Card.ActualWidth / 2, winning.Card.ActualHeight / 2),
            EffectsLayer);
        PlayShine(winning);
        PlayFlash(center);
        PlayShockwave(center, 90);
        PlayShockwave(center, 210);
        PlayBurst(center, 100);
        PlayShake(110);

        HideVs(260);
        winning.NeedsEntrance = true;
        losing.NeedsEntrance = true;

        return Task.Delay(ChoiceDuration);
    }

    public Task PlaySkipAsync()
    {
        _playing = true;
        foreach (var side in new[] { _left, _right })
        {
            side.ClearHighlight();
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
        _playing = true;
        var card = side == DuelSide.Left ? _left : _right;
        var other = side == DuelSide.Left ? _right : _left;
        card.ClearHighlight();
        other.ClearHighlight();
        Animate(other.Card, OpacityProperty, 1, 200, Ease.Out);
        Animate(other.Info, OpacityProperty, 1, 200, Ease.Out);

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
                _left.Bind(_viewModel.Duel.LeftMovie, OnHighlightChanged);
                OnMovieChanged(_left, _viewModel.Duel.LeftMovie?.Movie.Id, ref _leftMovieId, 0);
                break;
            case nameof(DuelViewModel.RightMovie):
                _right.Bind(_viewModel.Duel.RightMovie, OnHighlightChanged);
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

    private void OnHighlightChanged(CardVisual card, CardHighlight highlight)
    {
        if (!AnimationsEnabled || _playing || card.NeedsEntrance)
        {
            return;
        }

        switch (highlight)
        {
            case CardHighlight.Selected:
                var glow = new DropShadowEffect { Color = _glowColor, ShadowDepth = 0, BlurRadius = 0, Opacity = 0.8 };
                card.Card.Effect = glow;
                Animate(glow, DropShadowEffect.BlurRadiusProperty, 26, 260, Ease.Out);
                var breathing = new DoubleAnimation(26, 42, TimeSpan.FromMilliseconds(950))
                {
                    BeginTime = TimeSpan.FromMilliseconds(260),
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                };
                glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty, breathing, HandoffBehavior.Compose);
                SetHighlight(card, 1.05, -8, 1);
                break;
            case CardHighlight.Dimmed:
                card.Card.Effect = null;
                SetHighlight(card, 0.94, 0, 0.4);
                break;
            default:
                card.Card.Effect = null;
                SetHighlight(card, 1, 0, 1);
                break;
        }
    }

    private static void SetHighlight(CardVisual card, double scale, double lift, double opacity)
    {
        Animate(card.HighlightScale, ScaleTransform.ScaleXProperty, scale, 300, Ease.Back);
        Animate(card.HighlightScale, ScaleTransform.ScaleYProperty, scale, 300, Ease.Back);
        Animate(card.HighlightTranslate, TranslateTransform.YProperty, lift, 300, Ease.Back);
        Animate(card.Card, OpacityProperty, opacity, 240, Ease.Out);
        Animate(card.Info, OpacityProperty, opacity, 240, Ease.Out);
    }

    private void OnMovieChanged(CardVisual card, long? movieId, ref long? currentMovieId, int delay)
    {
        var changed = movieId != currentMovieId;
        currentMovieId = movieId;

        if (!AnimationsEnabled)
        {
            _playing = false;
            card.Reset();
            ResetVs();
            return;
        }

        if (movieId is null || (!changed && !card.NeedsEntrance))
        {
            return;
        }

        PlayEntrance(card, delay);
        _playing = _left.NeedsEntrance || _right.NeedsEntrance;

        if (_vsHidden || !_vsShown)
        {
            PopVs();
        }
    }

    private static void PlayEntrance(CardVisual card, int delay)
    {
        card.NeedsEntrance = false;
        card.Card.Effect = null;
        card.ClearHighlight();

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

    private static void Pulse(ScaleTransform scale, DependencyProperty property)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90)), Ease.Out));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1.12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420)), Ease.StrongBack));
        scale.BeginAnimation(property, animation);
    }

    private static void PlayShine(CardVisual card)
    {
        if (card.Shine is not { } shine)
        {
            return;
        }

        var sweep = new TranslateTransform(-1, 0);
        shine.Fill = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            RelativeTransform = sweep,
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.32),
                new GradientStop(Color.FromArgb(200, 255, 246, 220), 0.5),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.68),
            },
        };
        shine.BeginAnimation(OpacityProperty, null);
        shine.Opacity = 1;
        Animate(sweep, TranslateTransform.XProperty, 1, 560, Ease.InOut, 120);
        Animate(shine, OpacityProperty, 0, 160, Ease.Out, 640);
    }

    private void PlayFlash(Point center)
    {
        var width = Math.Max(1, EffectsLayer.ActualWidth);
        var height = Math.Max(1, EffectsLayer.ActualHeight);
        var flash = new Rectangle
        {
            Width = width,
            Height = height,
            Opacity = 0,
            Fill = new RadialGradientBrush
            {
                Center = new Point(center.X / width, center.Y / height),
                GradientOrigin = new Point(center.X / width, center.Y / height),
                RadiusX = 0.55,
                RadiusY = 0.75,
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(110, _glowColor.R, _glowColor.G, _glowColor.B), 0),
                    new GradientStop(Color.FromArgb(0, _glowColor.R, _glowColor.G, _glowColor.B), 1),
                },
            },
        };
        EffectsLayer.Children.Add(flash);

        var animation = new DoubleAnimationUsingKeyFrames();
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160)), Ease.Out));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)), Ease.In));
        animation.BeginTime = TimeSpan.FromMilliseconds(80);
        animation.Completed += (_, _) => EffectsLayer.Children.Remove(flash);
        flash.BeginAnimation(OpacityProperty, animation);
    }

    private void PlayShockwave(Point center, int delay)
    {
        const double size = 220;
        var scale = new ScaleTransform(0.3, 0.3);
        var ring = new Ellipse
        {
            Width = size,
            Height = size,
            Stroke = new SolidColorBrush(Color.FromRgb(0xFF, 0xD6, 0x70)),
            StrokeThickness = 7,
            Opacity = 0,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = scale,
            Effect = new BlurEffect { Radius = 3 },
        };
        Canvas.SetLeft(ring, center.X - size / 2);
        Canvas.SetTop(ring, center.Y - size / 2);
        EffectsLayer.Children.Add(ring);

        Animate(scale, ScaleTransform.ScaleXProperty, 3.4, 760, Ease.Out, delay);
        Animate(scale, ScaleTransform.ScaleYProperty, 3.4, 760, Ease.Out, delay);
        Animate(ring, Shape.StrokeThicknessProperty, 1, 760, Ease.Out, delay);

        var fade = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(760)), Ease.Out));
        fade.Completed += (_, _) => EffectsLayer.Children.Remove(ring);
        ring.BeginAnimation(OpacityProperty, fade);
    }

    private void PlayBurst(Point center, int delay)
    {
        for (var i = 0; i < ParticleCount; i++)
        {
            var angle = (Math.PI * 2 * i / ParticleCount) + (_random.NextDouble() * 0.3);
            var distance = 170 + (_random.NextDouble() * 260);
            var duration = 750 + _random.Next(450);
            var color = ParticleColors[_random.Next(ParticleColors.Length)];
            var isStar = _random.NextDouble() < 0.35;

            FrameworkElement particle = isStar
                ? new TextBlock
                {
                    Text = "✦",
                    FontSize = 13 + _random.Next(14),
                    Foreground = new SolidColorBrush(color),
                }
                : new Ellipse
                {
                    Width = 4 + _random.Next(6),
                    Height = 4 + _random.Next(6),
                    Fill = new SolidColorBrush(color),
                };
            particle.Effect = new DropShadowEffect { Color = color, ShadowDepth = 0, BlurRadius = 10, Opacity = 0.9 };
            particle.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            var move = new TranslateTransform();
            var spin = new RotateTransform();
            particle.RenderTransformOrigin = new Point(0.5, 0.5);
            particle.RenderTransform = new TransformGroup { Children = { spin, move } };
            particle.Opacity = 0;
            Canvas.SetLeft(particle, center.X - (particle.DesiredSize.Width / 2));
            Canvas.SetTop(particle, center.Y - (particle.DesiredSize.Height / 2));
            EffectsLayer.Children.Add(particle);

            var dx = Math.Cos(angle) * distance;
            var dy = Math.Sin(angle) * distance;
            Animate(move, TranslateTransform.XProperty, dx, duration, Ease.Out, delay);

            var fall = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
            fall.KeyFrames.Add(new EasingDoubleKeyFrame(dy * 0.85, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(duration * 0.45)), Ease.Out));
            fall.KeyFrames.Add(new EasingDoubleKeyFrame(dy + 90 + _random.Next(80), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(duration)), Ease.In));
            move.BeginAnimation(TranslateTransform.YProperty, fall);

            Animate(spin, RotateTransform.AngleProperty, (_random.NextDouble() - 0.5) * 540, duration, Ease.Out, delay);

            var fade = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(duration * 0.55))));
            fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(duration)), Ease.In));
            fade.Completed += (_, _) => EffectsLayer.Children.Remove(particle);
            particle.BeginAnimation(OpacityProperty, fade);
        }
    }

    private void PlayShake(int delay)
    {
        var shake = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
        var offsets = new[] { -7.0, 6, -4, 3, -1.5, 0 };
        for (var i = 0; i < offsets.Length; i++)
        {
            shake.KeyFrames.Add(new EasingDoubleKeyFrame(offsets[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(45 * (i + 1))), Ease.InOut));
        }

        _shake.BeginAnimation(TranslateTransform.XProperty, shake);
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
        public static readonly IEasingFunction InOut = new CubicEase { EasingMode = EasingMode.EaseInOut };
        public static readonly IEasingFunction Back = new BackEase { Amplitude = 0.45, EasingMode = EasingMode.EaseOut };
        public static readonly IEasingFunction StrongBack = new BackEase { Amplitude = 0.9, EasingMode = EasingMode.EaseOut };
    }

    private sealed class CardVisual
    {
        private MovieCardViewModel? _movie;
        private Action<CardVisual, CardHighlight>? _onHighlightChanged;

        public CardVisual(Control card, UIElement info, UIElement exclude, int direction)
        {
            Card = card;
            Info = info;
            Exclude = exclude;
            Direction = direction;

            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.RenderTransform = new TransformGroup { Children = { HighlightScale, Scale, Rotate, Translate, HighlightTranslate } };
            info.RenderTransform = InfoTranslate;
        }

        public Control Card { get; }

        public UIElement Info { get; }

        public UIElement Exclude { get; }

        public int Direction { get; }

        public ScaleTransform Scale { get; } = new();

        public RotateTransform Rotate { get; } = new();

        public TranslateTransform Translate { get; } = new();

        public ScaleTransform HighlightScale { get; } = new();

        public TranslateTransform HighlightTranslate { get; } = new();

        public TranslateTransform InfoTranslate { get; } = new();

        public bool NeedsEntrance { get; set; }

        public Rectangle? Shine
        {
            get
            {
                Card.ApplyTemplate();
                return Card.Template?.FindName("Shine", Card) as Rectangle;
            }
        }

        public void Bind(MovieCardViewModel? movie, Action<CardVisual, CardHighlight> onHighlightChanged)
        {
            if (ReferenceEquals(movie, _movie))
            {
                return;
            }

            if (_movie is not null)
            {
                _movie.PropertyChanged -= OnMoviePropertyChanged;
            }

            _movie = movie;
            _onHighlightChanged = onHighlightChanged;
            if (movie is not null)
            {
                movie.PropertyChanged += OnMoviePropertyChanged;
            }
        }

        public void ClearHighlight()
        {
            HighlightScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            HighlightScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            HighlightTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        }

        public void Reset()
        {
            NeedsEntrance = false;
            Card.Effect = null;
            ClearHighlight();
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

        private void OnMoviePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MovieCardViewModel.Highlight) && _movie is not null)
            {
                _onHighlightChanged?.Invoke(this, _movie.Highlight);
            }
        }
    }
}

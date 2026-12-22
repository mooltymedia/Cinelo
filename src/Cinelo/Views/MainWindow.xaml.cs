using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Cinelo.Core.Sounds;
using Cinelo.ViewModels;

namespace Cinelo.Views;

public partial class MainWindow : Window, IDuelAnimator
{
    private const int ChoiceDuration = 700;
    private const int SkipDuration = 280;
    private const int ExclusionDuration = 340;
    private const int ParticleCount = 40;
    private const int RankMoveDuration = 1100;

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
    private readonly ScaleTransform _vsPunch = new();
    private readonly ScaleTransform _bannerScale = new();
    private readonly TranslateTransform _stripTranslate = new();
    private readonly TranslateTransform _shake = new();
    private readonly Color _glowColor;
    private readonly Color _gainColor;
    private readonly Color _lossColor;
    private readonly Random _random = new();
    private long? _leftMovieId;
    private long? _rightMovieId;
    private bool _vsHidden;
    private bool _vsShown;
    private bool _playing;
    private bool _showdownScheduled;
    private readonly List<UIElement> _introElements = [];
    private readonly List<(UIElement Element, DuelSide? Side)> _stageElements = [];
    private int? _stageLevel;
    private Point _winnerCenter;
    private Point _loserCenter;

    public MainWindow(MainViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _glowColor = ((SolidColorBrush)FindResource("AccentBrush")).Color;
        _gainColor = ((SolidColorBrush)FindResource("GainBrush")).Color;
        _lossColor = ((SolidColorBrush)FindResource("LossBrush")).Color;
        _left = new CardVisual(LeftCard, LeftInfo, LeftExclude, -1);
        _right = new CardVisual(RightCard, RightInfo, RightExclude, 1);

        VsText.RenderTransformOrigin = new Point(0.5, 0.5);
        VsText.RenderTransform = new TransformGroup { Children = { _vsScale, _vsPunch } };
        ShowdownBanner.RenderTransformOrigin = new Point(0.5, 0.5);
        ShowdownBanner.RenderTransform = _bannerScale;
        ApplyShowdownLook();
        LastDuelStrip.RenderTransform = _stripTranslate;
        ContentRoot.RenderTransform = _shake;

        StageLayer.SizeChanged += OnStageSizeChanged;
        viewModel.Duel.Animator = this;
        viewModel.Duel.PropertyChanged += OnDuelPropertyChanged;
    }

    private bool AnimationsEnabled => _viewModel.Duel.AnimationsEnabled;

    private void OnProfileButtonClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = ProfileButton,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
        };

        var iconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        var accent = (Brush)FindResource("AccentBrush");

        foreach (var choice in _viewModel.Profiles)
        {
            var avatar = new ProfileAvatar
            {
                ProfileName = choice.Name,
                Kind = choice.Profile.Kind,
                Width = 24,
                Height = 24,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var name = new TextBlock
            {
                Text = choice.Name,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var check = new TextBlock
            {
                Text = "\uE73E",
                FontFamily = iconFont,
                FontSize = 12,
                Foreground = accent,
                Margin = new Thickness(16, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = choice.IsCurrent ? Visibility.Visible : Visibility.Hidden,
            };

            if (choice.IsCurrent)
            {
                name.FontWeight = FontWeights.SemiBold;
                name.Foreground = accent;
            }

            var header = new Grid { MinWidth = 150, Margin = new Thickness(0, 2, 0, 2) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(name, 1);
            Grid.SetColumn(check, 2);
            header.Children.Add(avatar);
            header.Children.Add(name);
            header.Children.Add(check);

            menu.Items.Add(new MenuItem
            {
                Header = header,
                ToolTip = choice.KindText,
                Command = _viewModel.SwitchProfileCommand,
                CommandParameter = choice,
            });
        }

        var manage = new StackPanel { Orientation = Orientation.Horizontal };
        manage.Children.Add(new TextBlock
        {
            Text = "\uE713",
            FontFamily = iconFont,
            FontSize = 15,
            Width = 24,
            TextAlignment = TextAlignment.Center,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        manage.Children.Add(new TextBlock
        {
            Text = "Gérer les profils...",
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });

        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem
        {
            Header = manage,
            Command = _viewModel.ManageProfilesCommand,
        });

        menu.IsOpen = true;
    }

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
        Animate(winning.Translate, TranslateTransform.YProperty, -6, 420, Ease.Back, 90);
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

        var center = CenterOf(winning.Card);
        _winnerCenter = center;
        _loserCenter = CenterOf(losing.Card);
        PlayShine(winning);
        PlayFlash(center);
        PlayBurst(center, 100);
        PlayShake(110);

        FadeStage(winner);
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

        FadeStage(null);
        HideVs(200);
        return Task.Delay(SkipDuration);
    }

    public Task PlayExclusionAsync(DuelSide side)
    {
        _playing = true;
        var card = side == DuelSide.Left ? _left : _right;
        var other = side == DuelSide.Left ? _right : _left;
        FadeStage(null);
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
            case nameof(DuelViewModel.Showdown):
                ApplyShowdownLook();
                break;
            case nameof(DuelViewModel.LastDuel):
            case nameof(DuelViewModel.LastResultMessage):
                if (AnimationsEnabled && _viewModel.Duel.HasLastAction)
                {
                    Animate(LastDuelStrip, OpacityProperty, 1, 380, Ease.Out, 120, 0);
                    Animate(_stripTranslate, TranslateTransform.YProperty, 0, 420, Ease.Back, 120, 18);
                }

                if (AnimationsEnabled && e.PropertyName == nameof(DuelViewModel.LastDuel))
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        AnimateResult(WinnerResult);
                        AnimateResult(LoserResult);
                    }, DispatcherPriority.Loaded);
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
                Animate(glow, DropShadowEffect.BlurRadiusProperty, 20, 260, Ease.Out);
                var breathing = new DoubleAnimation(20, 32, TimeSpan.FromMilliseconds(950))
                {
                    BeginTime = TimeSpan.FromMilliseconds(260),
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                };
                glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty, breathing, HandoffBehavior.Compose);
                SetHighlight(card, 1.03, 0, 1);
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
        ScheduleShowdown();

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

    private static void PlayShine(CardVisual card, int delay = 0)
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
        Animate(sweep, TranslateTransform.XProperty, 1, 560, Ease.InOut, delay + 120);
        Animate(shine, OpacityProperty, 0, 160, Ease.Out, delay + 640);
    }

    private void PlayFlash(Point center, int delay = 0, double strength = 1)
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
                    new GradientStop(Color.FromArgb((byte)Math.Min(255, 110 * strength), _glowColor.R, _glowColor.G, _glowColor.B), 0),
                    new GradientStop(Color.FromArgb(0, _glowColor.R, _glowColor.G, _glowColor.B), 1),
                },
            },
        };
        EffectsLayer.Children.Add(flash);

        var animation = new DoubleAnimationUsingKeyFrames();
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160)), Ease.Out));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)), Ease.In));
        animation.BeginTime = TimeSpan.FromMilliseconds(80 + delay);
        animation.Completed += (_, _) => EffectsLayer.Children.Remove(flash);
        flash.BeginAnimation(OpacityProperty, animation);
    }

    private void PlayBurst(Point center, int delay, int count = ParticleCount, double reach = 1)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = (Math.PI * 2 * i / count) + (_random.NextDouble() * 0.3);
            var distance = (170 + (_random.NextDouble() * 260)) * reach;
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
                    Width = 8 + _random.Next(10),
                    Height = 8 + _random.Next(10),
                    Fill = new RadialGradientBrush
                    {
                        GradientStops =
                        {
                            new GradientStop(Colors.White, 0),
                            new GradientStop(color, 0.3),
                            new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1),
                        },
                    },
                };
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

    private void ScheduleShowdown()
    {
        if (_showdownScheduled)
        {
            return;
        }

        _showdownScheduled = true;
        Dispatcher.BeginInvoke(() =>
        {
            _showdownScheduled = false;
            PlayShowdown(_viewModel.Duel.Showdown);
        }, DispatcherPriority.Loaded);
    }

    private void ApplyShowdownLook()
    {
        var gold = (Brush)FindResource("GoldTextBrush");
        switch (_viewModel.Duel.Showdown)
        {
            case DuelShowdown.Top10:
                ShowdownPill.Background = (Brush)FindResource("GoldMedalBrush");
                ShowdownPill.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xF1, 0xB0));
                ShowdownTitle.Foreground = new SolidColorBrush(Color.FromRgb(0x3A, 0x2A, 0x00));
                break;
            case DuelShowdown.Top20:
                ShowdownPill.Background = new SolidColorBrush(Color.FromArgb(0x47, 0xFF, 0xC9, 0x3C));
                ShowdownPill.BorderBrush = gold;
                ShowdownTitle.Foreground = gold;
                break;
            case DuelShowdown.Top100:
                ShowdownPill.Background = Brushes.Transparent;
                ShowdownPill.BorderBrush = new SolidColorBrush(Color.FromArgb(0x59, 0xFF, 0xC9, 0x3C));
                ShowdownTitle.Foreground = gold;
                break;
            default:
                ShowdownPill.Background = new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xC9, 0x3C));
                ShowdownPill.BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xC9, 0x3C));
                ShowdownTitle.Foreground = gold;
                break;
        }
    }

    private void PlayShowdown(DuelShowdown showdown)
    {
        ClearShowdownIntro();
        ClearStage();
        StopVsAura();
        if (!AnimationsEnabled || showdown == DuelShowdown.None)
        {
            return;
        }

        var power = showdown switch
        {
            DuelShowdown.Top10 => 3,
            DuelShowdown.Top20 => 2,
            DuelShowdown.Top50 => 1,
            _ => 0,
        };

        var width = Math.Max(1, EffectsLayer.ActualWidth);
        var height = Math.Max(1, EffectsLayer.ActualHeight);
        var screenCenter = new Point(width / 2, height * 0.42);
        var timing = new ShowdownTiming(power);
        const int start = ShowdownTiming.Start;
        var impact = timing.Impact;
        var exit = timing.Exit;
        var reveal = timing.Reveal;

        var dim = new Rectangle
        {
            Width = width,
            Height = height,
            Opacity = 0,
            Fill = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.42),
                GradientOrigin = new Point(0.5, 0.42),
                RadiusX = 0.75,
                RadiusY = 0.75,
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0xB3, 0x0B, 0x08, 0x02), 0),
                    new GradientStop(Color.FromArgb(0xFA, 0x00, 0x00, 0x00), 1),
                },
            },
        };
        AddIntro(dim, 0, 0);
        dim.BeginAnimation(OpacityProperty, Hold(0, 0.7 + (0.08 * power), start, 160, exit, 380, Ease.Out));

        if (timing.HasCurtain)
        {
            PlayCurtain(width, height, start, 760, exit);
        }

        if (power >= 1)
        {
            var barHeight = 40 + (16 * power);
            foreach (var top in new[] { true, false })
            {
                var bar = new Rectangle { Width = width, Height = barHeight, Fill = Brushes.Black, RenderTransform = new TranslateTransform() };
                AddIntro(bar, 0, top ? 0 : height - barHeight);
                var from = top ? -barHeight : barHeight;
                bar.RenderTransform.BeginAnimation(TranslateTransform.YProperty, Hold(from, 0, start, 260, exit, 360, Ease.Out));
            }
        }

        PlaySearchlights(screenCenter, timing, width, height);
        LightStage(power, exit + 350);
        PlayDust(26 + (10 * power), exit, width, height);

        var glow = new Ellipse
        {
            Width = 760,
            Height = 300,
            Opacity = 0,
            Fill = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0x8C, 0xFF, 0xC9, 0x3C), 0),
                    new GradientStop(Color.FromArgb(0x00, 0xE5, 0xA0, 0x0D), 1),
                },
            },
        };
        AddIntro(glow, screenCenter.X - 380, screenCenter.Y - 150);
        glow.BeginAnimation(OpacityProperty, Hold(0, 0.4, impact, 200, exit, 300, Ease.Out));

        var titleShine = new TranslateTransform(-0.7, 0);
        var titleBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0.3),
            EndPoint = new Point(1, 0.7),
            RelativeTransform = titleShine,
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0xF4, 0xB9, 0x32), 0.3),
                new GradientStop(Color.FromRgb(0xFF, 0xFD, 0xF2), 0.5),
                new GradientStop(Color.FromRgb(0xF4, 0xB9, 0x32), 0.7),
            },
        };
        titleShine.BeginAnimation(TranslateTransform.XProperty, Hold(-0.7, 0.8, impact + 120, 900, int.MaxValue, 0, Ease.InOut));

        var title = new TextBlock
        {
            Text = DuelShowdowns.Title(showdown),
            FontSize = 60 + (12 * power),
            FontWeight = FontWeights.Black,
            Foreground = titleBrush,
            Opacity = 0,
        };
        title.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var titleSize = title.DesiredSize;
        var titleScale = new ScaleTransform(1, 1, titleSize.Width / 2, titleSize.Height / 2);
        var titleMove = new TranslateTransform();
        title.RenderTransform = new TransformGroup { Children = { titleScale, titleMove } };
        AddIntro(title, screenCenter.X - (titleSize.Width / 2), screenCenter.Y - (titleSize.Height / 2));

        var zoom = new DoubleAnimationUsingKeyFrames();
        zoom.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.78, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        zoom.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.78, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(impact - 80))));
        zoom.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(impact + 340)), Ease.Out));
        zoom.KeyFrames.Add(new LinearDoubleKeyFrame(1.05, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(exit))));
        zoom.KeyFrames.Add(new EasingDoubleKeyFrame(0.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(exit + 380)), Ease.In));
        titleScale.BeginAnimation(ScaleTransform.ScaleXProperty, zoom);
        titleScale.BeginAnimation(ScaleTransform.ScaleYProperty, zoom);
        title.BeginAnimation(OpacityProperty, Hold(0, 1, impact - 80, 260, exit + 220, 160, Ease.Out));

        var banner = CenterOf(ShowdownBanner);
        titleMove.BeginAnimation(TranslateTransform.XProperty, Hold(0, banner.X - screenCenter.X, exit, 380, int.MaxValue, 0, Ease.In));
        titleMove.BeginAnimation(TranslateTransform.YProperty, Hold(0, banner.Y - screenCenter.Y, exit, 380, int.MaxValue, 0, Ease.In));

        var subtitle = new TextBlock
        {
            Text = ShowdownSubtitle(showdown),
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xE6, 0xC8)),
            Opacity = 0,
            RenderTransform = new TranslateTransform(),
        };
        subtitle.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        AddIntro(subtitle, screenCenter.X - (subtitle.DesiredSize.Width / 2), screenCenter.Y + (titleSize.Height / 2) + 14);
        subtitle.BeginAnimation(OpacityProperty, Hold(0, 1, impact + 120, 240, exit, 200, Ease.Out));
        subtitle.RenderTransform.BeginAnimation(TranslateTransform.YProperty, Hold(16, 0, impact + 120, 320, int.MaxValue, 0, Ease.Out));

        PlayFlash(screenCenter, impact - 80, 0.5 + (0.15 * power));
        Panel.SetZIndex(title, 1);
        Panel.SetZIndex(subtitle, 1);
        PlayFlare(new Point(screenCenter.X, screenCenter.Y + (titleSize.Height / 2)), impact, width * (0.8 + (0.15 * power)));
        PlayBurst(screenCenter, impact, 14 + (8 * power), 0.9 + (0.15 * power));
        if (power >= 1)
        {
            PlayCameraFlashes(5 + (5 * power), impact + 100, exit, width, height);
        }

        if (power == 3)
        {
            PlayConfetti(70, exit + 100, width, height);
        }

        ShowdownBanner.BeginAnimation(OpacityProperty, Hold(0, 1, reveal, 160, int.MaxValue, 0, Ease.Out));
        _bannerScale.BeginAnimation(ScaleTransform.ScaleXProperty, Hold(1.5, 1, reveal, 420, int.MaxValue, 0, Ease.StrongBack));
        _bannerScale.BeginAnimation(ScaleTransform.ScaleYProperty, Hold(1.5, 1, reveal, 420, int.MaxValue, 0, Ease.StrongBack));

        var punch = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(reveal + 80) };
        punch.KeyFrames.Add(new EasingDoubleKeyFrame(1.45 + (0.1 * power), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110)), Ease.Out));
        punch.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700)), new ElasticEase { Oscillations = 3, Springiness = 4, EasingMode = EasingMode.EaseOut }));
        _vsPunch.BeginAnimation(ScaleTransform.ScaleXProperty, punch);
        _vsPunch.BeginAnimation(ScaleTransform.ScaleYProperty, punch);

        Animate(VsAuraScale, ScaleTransform.ScaleXProperty, 1, 420, Ease.Back, reveal + 80, 0.3);
        Animate(VsAuraScale, ScaleTransform.ScaleYProperty, 1, 420, Ease.Back, reveal + 80, 0.3);
        var auraLevel = 0.45 + (0.1 * power);
        var aura = Hold(0, auraLevel, reveal + 80, 200, int.MaxValue, 0, Ease.Out);
        aura.Completed += (_, _) =>
        {
            if (VsAura.Opacity > 0)
            {
                VsAura.BeginAnimation(OpacityProperty, new DoubleAnimation(auraLevel, auraLevel * 0.45, TimeSpan.FromMilliseconds(1100 - (150 * power)))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                });
            }
        };
        VsAura.BeginAnimation(OpacityProperty, aura);

        var vsCenter = CenterOf(VsText);
        PlayBurst(vsCenter, reveal + 80, 18 + (8 * power), 0.6 + (0.15 * power));
        if (power >= 1)
        {
            PlayShine(_left, reveal);
            PlayShine(_right, reveal + 120);
        }
    }

    private string ShowdownSubtitle(DuelShowdown showdown)
    {
        var left = _viewModel.Duel.LeftMovie?.Rank;
        var right = _viewModel.Duel.RightMovie?.Rank;
        if (left is not { } a || right is not { } b)
        {
            return DuelShowdowns.Subtitle(showdown);
        }

        return $"{DuelShowdowns.Subtitle(showdown)}  ·  {FrenchFormat.Ordinal(Math.Min(a, b))} contre {FrenchFormat.Ordinal(Math.Max(a, b))}";
    }

    private static DoubleAnimationUsingKeyFrames Hold(double from, double to, int delay, int duration, int exit, int exitDuration, IEasingFunction easing)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay + duration)), easing));
        if (exit != int.MaxValue)
        {
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(exit))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(exit + exitDuration)), Ease.In));
        }

        return animation;
    }

    private void AddIntro(UIElement element, double left, double top)
    {
        element.IsHitTestVisible = false;
        Canvas.SetLeft(element, left);
        Canvas.SetTop(element, top);
        EffectsLayer.Children.Add(element);
        _introElements.Add(element);
    }

    private void ClearShowdownIntro()
    {
        foreach (var element in _introElements)
        {
            EffectsLayer.Children.Remove(element);
        }

        _introElements.Clear();
    }

    private void PlayCurtain(double width, double height, int start, int duration, int exit)
    {
        foreach (var isLeft in new[] { true, false })
        {
            var panelWidth = (width / 2) + 24;
            var folds = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, 0),
                EndPoint = new Point(64, 0),
                SpreadMethod = GradientSpreadMethod.Repeat,
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(0x3D, 0x06, 0x10), 0),
                    new GradientStop(Color.FromRgb(0x9B, 0x16, 0x2B), 0.38),
                    new GradientStop(Color.FromRgb(0x7A, 0x0F, 0x20), 0.6),
                    new GradientStop(Color.FromRgb(0x3D, 0x06, 0x10), 1),
                },
            };
            var shade = new LinearGradientBrush(Color.FromArgb(0x99, 0, 0, 0), Color.FromArgb(0x26, 0, 0, 0), 90);
            var gather = new ScaleTransform(0, 1, isLeft ? 0 : panelWidth, 0);
            var panel = new Canvas { Width = panelWidth, Height = height, RenderTransform = gather };
            panel.Children.Add(new Rectangle { Width = panelWidth, Height = height, Fill = folds });
            panel.Children.Add(new Rectangle { Width = panelWidth, Height = height, Fill = shade });
            AddIntro(panel, isLeft ? 0 : width - panelWidth, 0);
            gather.BeginAnimation(ScaleTransform.ScaleXProperty, Hold(0, 1, start, duration, exit, 720, Ease.InOut));
        }
    }

    private static List<(LightBeam Beam, DuelSide? Side)> CreateBeams(int level, double width, double height)
    {
        var length = Math.Max(width, height) * 1.05;
        var beams = new List<(LightBeam, DuelSide?)>
        {
            (new LightBeam(new Point(width * 0.05, -10), 190, length), DuelSide.Left),
            (new LightBeam(new Point(width * 0.95, -10), 190, length), DuelSide.Right),
        };

        if (level >= 1)
        {
            beams.Add((new LightBeam(new Point(width * 0.02, height + 10), 130, length), null));
            beams.Add((new LightBeam(new Point(width * 0.98, height + 10), 130, length), null));
        }

        if (level >= 2)
        {
            beams.Add((new LightBeam(new Point(width * 0.42, -10), 150, length), DuelSide.Left));
            beams.Add((new LightBeam(new Point(width * 0.58, -10), 150, length), DuelSide.Right));
        }

        return beams;
    }

    private double StageAngle(LightBeam beam, DuelSide? side, double width, double height) => side switch
    {
        DuelSide.Left => beam.AngleTo(CenterOf(LeftCard)),
        DuelSide.Right => beam.AngleTo(CenterOf(RightCard)),
        _ => beam.AngleTo(new Point(beam.Origin.X < width / 2 ? width * 0.2 : width * 0.8, height * 0.1)),
    };

    private void PlaySearchlights(Point target, ShowdownTiming timing, double width, double height)
    {
        var strength = 0.95 - (0.1 * timing.Level);
        foreach (var (beam, side) in CreateBeams(timing.Level, width, height))
        {
            var aim = beam.AngleTo(target);
            var isFromFloor = beam.Origin.Y > height / 2;
            var landing = StageAngle(beam, side, width, height);
            if (isFromFloor && Math.Abs(landing - aim) > 180)
            {
                landing += landing < aim ? 360 : -360;
            }

            var locked = timing.Impact - 60;
            var search = new DoubleAnimationUsingKeyFrames();
            var steps = timing.HasCurtain ? 3 : 2;
            var direction = beam.Origin.X < width / 2 ? 1 : -1;
            for (var step = 0; step < steps; step++)
            {
                var time = ShowdownTiming.Start + ((locked - 420 - ShowdownTiming.Start) * step / Math.Max(1, steps - 1));
                var angle = aim + (direction * (12 + (_random.NextDouble() * 22)));
                direction = -direction;
                search.KeyFrames.Add(new EasingDoubleKeyFrame(angle, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(step == 0 ? 0 : time)), new SineEase { EasingMode = EasingMode.EaseInOut }));
            }

            search.KeyFrames.Add(new EasingDoubleKeyFrame(aim, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(locked)), Ease.InOut));
            search.KeyFrames.Add(new EasingDoubleKeyFrame(aim + (direction * 1.5), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(timing.Exit)), Ease.InOut));
            search.KeyFrames.Add(new EasingDoubleKeyFrame(landing, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(timing.Exit + 700)), Ease.InOut));
            beam.Rotation.BeginAnimation(RotateTransform.AngleProperty, search);

            EffectsLayer.Children.Add(beam.Element);
            _introElements.Add(beam.Element);
            var glow = new DoubleAnimationUsingKeyFrames();
            foreach (var (time, level) in new[]
            {
                (0, 0.0),
                (ShowdownTiming.Start, 0.0),
                (ShowdownTiming.Start + 260, strength * 0.7),
                (locked, strength * 0.8),
                (timing.Impact + 80, Math.Min(1, strength * 1.2)),
                (timing.Impact + 500, strength),
                (timing.Exit + 450, strength * 0.7),
                (timing.Exit + 1050, 0.0),
            })
            {
                glow.KeyFrames.Add(new LinearDoubleKeyFrame(level, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(time))));
            }

            beam.Element.BeginAnimation(OpacityProperty, glow);
        }
    }

    private void LightStage(int level, int delay)
    {
        ClearStage();
        _stageLevel = level;
        var width = Math.Max(1, StageLayer.ActualWidth);
        var height = Math.Max(1, StageLayer.ActualHeight);

        foreach (var (card, side) in new[] { (LeftCard, DuelSide.Left), (RightCard, DuelSide.Right) })
        {
            var center = CenterOf(card);
            var halo = new Ellipse
            {
                Width = card.ActualWidth * 2.1,
                Height = card.ActualHeight * 1.55,
                Opacity = 0,
                Fill = new RadialGradientBrush
                {
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb(0x8C, 0xFF, 0xEC, 0xC2), 0.35),
                        new GradientStop(Color.FromArgb(0x33, 0xFF, 0xD9, 0x8A), 0.68),
                        new GradientStop(Color.FromArgb(0x00, 0xFF, 0xD0, 0x70), 1),
                    },
                },
            };
            Canvas.SetLeft(halo, center.X - (halo.Width / 2));
            Canvas.SetTop(halo, center.Y - (halo.Height / 2));
            AddStage(halo, side, 0.5 + (0.08 * level), delay);
        }

        foreach (var (beam, side) in CreateBeams(level, width, height))
        {
            var aim = StageAngle(beam, side, width, height);
            var swing = side is null ? 11 : 1.4;
            var direction = beam.Origin.X < width / 2 ? 1 : -1;
            beam.Rotation.Angle = aim;
            beam.Rotation.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(aim, aim + (direction * swing), TimeSpan.FromMilliseconds(side is null ? 4200 : 3400))
            {
                BeginTime = TimeSpan.FromMilliseconds(delay + 700),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            });
            AddStage(beam.Element, side, side is null ? 0.5 : 0.8, delay);
        }
    }

    private void AddStage(UIElement element, DuelSide? side, double opacity, int delay)
    {
        StageLayer.Children.Add(element);
        _stageElements.Add((element, side));
        element.BeginAnimation(OpacityProperty, Hold(0, opacity, delay, 600, int.MaxValue, 0, Ease.InOut));
    }

    private void FadeStage(DuelSide? winner)
    {
        _stageLevel = null;
        foreach (var (element, side) in _stageElements)
        {
            if (winner is not null && side == winner)
            {
                var salute = new DoubleAnimationUsingKeyFrames();
                salute.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220)), Ease.Out));
                salute.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(900))));
                salute.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1500)), Ease.In));
                element.BeginAnimation(OpacityProperty, salute);
            }
            else
            {
                Animate(element, OpacityProperty, 0, 260, Ease.Out);
            }
        }
    }

    private void ClearStage()
    {
        _stageLevel = null;
        _stageElements.Clear();
        StageLayer.Children.Clear();
    }

    private void OnStageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_stageLevel is { } level)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_stageLevel == level)
                {
                    LightStage(level, 0);
                }
            }, DispatcherPriority.Loaded);
        }
    }

    private void PlayDust(int count, int exit, double width, double height)
    {
        for (var i = 0; i < count; i++)
        {
            var size = 1.5 + (_random.NextDouble() * 2.5);
            var drift = new TranslateTransform();
            var mote = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0xF2, 0xD2)),
                Opacity = 0,
                RenderTransform = drift,
            };
            AddIntro(mote, width * (0.1 + (0.8 * _random.NextDouble())), height * (0.1 + (0.75 * _random.NextDouble())));
            Animate(drift, TranslateTransform.XProperty, _random.Next(-60, 60), exit + 600, Ease.InOut);
            Animate(drift, TranslateTransform.YProperty, _random.Next(-70, 30), exit + 600, Ease.InOut);
            mote.BeginAnimation(OpacityProperty, Hold(0, 0.25 + (_random.NextDouble() * 0.5), 200 + _random.Next(600), 500, exit, 400, Ease.Out));
        }
    }

    private void PlayCameraFlashes(int count, int from, int to, double width, double height)
    {
        for (var i = 0; i < count; i++)
        {
            var size = 90 + _random.Next(130);
            var center = new Point(width * _random.NextDouble(), height * (i % 3 == 0 ? 0.1 + (_random.NextDouble() * 0.1) : 0.66 + (_random.NextDouble() * 0.28)));
            var flash = new Ellipse
            {
                Width = size,
                Height = size,
                Opacity = 0,
                Fill = new RadialGradientBrush
                {
                    GradientStops =
                    {
                        new GradientStop(Colors.White, 0),
                        new GradientStop(Color.FromArgb(0xCC, 0xF4, 0xF8, 0xFF), 0.14),
                        new GradientStop(Color.FromArgb(0x33, 0xDC, 0xE8, 0xFF), 0.45),
                        new GradientStop(Color.FromArgb(0x00, 0xDC, 0xE8, 0xFF), 1),
                    },
                },
            };
            AddIntro(flash, center.X - (size / 2.0), center.Y - (size / 2.0));

            var blink = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(from + ((to - from) * i / count) + _random.Next(60)) };
            blink.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
            blink.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)), Ease.Out));
            flash.BeginAnimation(OpacityProperty, blink);
        }
    }

    private void PlayConfetti(int count, int delay, double width, double height)
    {
        for (var i = 0; i < count; i++)
        {
            var flip = new ScaleTransform();
            var turn = new RotateTransform(_random.Next(360));
            var move = new TranslateTransform();
            var piece = new Rectangle
            {
                Width = 7 + _random.Next(6),
                Height = 11 + _random.Next(8),
                Fill = new SolidColorBrush(ParticleColors[_random.Next(ParticleColors.Length)]),
                Opacity = 0,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new TransformGroup { Children = { flip, turn, move } },
            };
            AddIntro(piece, width * _random.NextDouble(), -24);

            var begin = delay + _random.Next(700);
            var duration = 1900 + _random.Next(1100);
            Animate(move, TranslateTransform.YProperty, height + 60, duration, new SineEase { EasingMode = EasingMode.EaseIn }, begin);
            Animate(move, TranslateTransform.XProperty, _random.Next(-110, 110), duration, Ease.InOut, begin);
            Animate(turn, RotateTransform.AngleProperty, turn.Angle + _random.Next(-260, 260), duration, Ease.Out, begin);
            flip.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, -1, TimeSpan.FromMilliseconds(260 + _random.Next(260)))
            {
                AutoReverse = true,
                RepeatBehavior = new RepeatBehavior(TimeSpan.FromMilliseconds(begin + duration)),
            });
            piece.BeginAnimation(OpacityProperty, Hold(0, 0.95, begin, 80, begin + (int)(duration * 0.75), (int)(duration * 0.25), Ease.Out));
        }
    }

    private void PlayFlare(Point center, int delay, double width)
    {
        var scale = new ScaleTransform(0, 1);
        var flare = new Ellipse
        {
            Width = width,
            Height = 10,
            Opacity = 0,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = scale,
            Fill = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(0xFF, 0xFB, 0xEA), 0),
                    new GradientStop(Color.FromArgb(0xB3, 0xFF, 0xC9, 0x3C), 0.35),
                    new GradientStop(Color.FromArgb(0x00, 0xFF, 0xC9, 0x3C), 1),
                },
            },
        };
        AddIntro(flare, center.X - (width / 2), center.Y - 5);

        Animate(scale, ScaleTransform.ScaleXProperty, 1, 260, Ease.Out, delay, 0);
        var fade = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)), Ease.In));
        fade.Completed += (_, _) => EffectsLayer.Children.Remove(flare);
        flare.BeginAnimation(OpacityProperty, fade);
    }

    private void StopVsAura()
    {
        VsAura.BeginAnimation(OpacityProperty, null);
        VsAura.Opacity = 0;
    }

    public Task ShowOutcomeAsync(DuelResultViewModel duel)
    {
        var shown = ShowRankMove(duel.Winner, new Point(_winnerCenter.X + 128, _winnerCenter.Y - 222));
        shown |= ShowRankMove(duel.Loser, new Point(_loserCenter.X + 112, _loserCenter.Y - 150));
        return shown ? Task.Delay(RankMoveDuration + 60) : Task.CompletedTask;
    }

    private Point CenterOf(FrameworkElement element) =>
        element.TranslatePoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2), EffectsLayer);

    private bool ShowRankMove(DuelResultSideViewModel side, Point anchor)
    {
        var up = side.IsRankUp;
        if (!up && !side.IsRankDown)
        {
            return false;
        }

        var color = up ? _gainColor : _lossColor;
        var label = side.IsNewEntry ? "Nouveau" : FrenchFormat.Places(Math.Abs(side.RankMove));
        var direction = up ? -1 : 1;

        for (var ghost = 6; ghost >= 1; ghost--)
        {
            var trail = CreateArrow(color, up);
            PlaceAt(trail, anchor);
            LaunchArrow(trail, direction, ghost * 30, 0.55 - (ghost * 0.07));
        }

        var arrow = CreateArrow(color, up);
        PlaceAt(arrow, anchor);
        arrow.Effect = new DropShadowEffect { Color = color, ShadowDepth = 0, BlurRadius = 22, Opacity = 1 };
        LaunchArrow(arrow, direction, 0, 1);

        var text = new TextBlock
        {
            Text = label,
            FontSize = 22,
            FontWeight = FontWeights.Black,
            Foreground = new SolidColorBrush(color),
            Effect = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 0, BlurRadius = 10, Opacity = 0.9 },
            Opacity = 0,
        };
        text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(text, anchor.X - text.DesiredSize.Width - 30);
        Canvas.SetTop(text, anchor.Y - (text.DesiredSize.Height / 2));
        var textMove = new TranslateTransform(14, 0);
        text.RenderTransform = textMove;
        EffectsLayer.Children.Add(text);

        Animate(textMove, TranslateTransform.XProperty, 0, 320, Ease.Out, 80);
        Animate(textMove, TranslateTransform.YProperty, 60 * direction, 380, Ease.In, 720);
        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280)), Ease.Out));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(780))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1080)), Ease.In));
        fade.Completed += (_, _) => EffectsLayer.Children.Remove(text);
        text.BeginAnimation(OpacityProperty, fade);
        return true;
    }
    private static Polygon CreateArrow(Color color, bool up)
    {
        var light = Color.FromArgb(255, (byte)Math.Min(255, color.R + 120), (byte)Math.Min(255, color.G + 90), (byte)Math.Min(255, color.B + 120));
        return new Polygon
        {
            Points = up
                ? [new Point(0, 34), new Point(20, 0), new Point(40, 34)]
                : [new Point(0, 0), new Point(40, 0), new Point(20, 34)],
            Fill = new LinearGradientBrush(up ? light : color, up ? color : light, 90),
            Opacity = 0,
            RenderTransformOrigin = new Point(0.5, 0.5),
        };
    }

    private void PlaceAt(FrameworkElement element, Point anchor)
    {
        Canvas.SetLeft(element, anchor.X - 20);
        Canvas.SetTop(element, anchor.Y - 17);
        EffectsLayer.Children.Add(element);
    }

    private void LaunchArrow(FrameworkElement arrow, int direction, int lag, double opacity)
    {
        var scale = new ScaleTransform(0, 0);
        var move = new TranslateTransform();
        arrow.RenderTransform = new TransformGroup { Children = { scale, move } };

        var pop = new DoubleAnimationUsingKeyFrames();
        pop.KeyFrames.Add(new EasingDoubleKeyFrame(1.4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180)), Ease.Out));
        pop.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(360)), Ease.InOut));
        pop.KeyFrames.Add(new EasingDoubleKeyFrame(direction < 0 ? 0.75 : 1.15, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(RankMoveDuration)), Ease.In));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        var travel = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(lag) };
        travel.KeyFrames.Add(new EasingDoubleKeyFrame(8 * direction, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(360)), Ease.InOut));
        travel.KeyFrames.Add(new EasingDoubleKeyFrame(-16 * direction, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(720)), Ease.Out));
        travel.KeyFrames.Add(new EasingDoubleKeyFrame(260 * direction, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(RankMoveDuration)), Ease.In));
        move.BeginAnimation(TranslateTransform.YProperty, travel);

        var fade = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(lag) };
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(opacity, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120)), Ease.Out));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(opacity, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(840))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(RankMoveDuration)), Ease.In));
        fade.Completed += (_, _) => EffectsLayer.Children.Remove(arrow);
        arrow.BeginAnimation(OpacityProperty, fade);
    }
    private void PlayShake(int delay, double amplitude = 1)
    {
        var shake = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
        var offsets = new[] { -7.0, 6, -4, 3, -1.5, 0 };
        for (var i = 0; i < offsets.Length; i++)
        {
            shake.KeyFrames.Add(new EasingDoubleKeyFrame(offsets[i] * amplitude, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(45 * (i + 1))), Ease.InOut));
        }

        _shake.BeginAnimation(TranslateTransform.XProperty, shake);
    }

    private void AnimateResult(ContentPresenter presenter)
    {
        if (presenter.Content is not DuelResultSideViewModel side || presenter.ContentTemplate is not { } template)
        {
            return;
        }

        presenter.ApplyTemplate();
        T? Find<T>(string name) where T : class => template.FindName(name, presenter) as T;

        const int start = 380;
        const int count = 1100;

        if (Find<TextBlock>("Rank") is { } rank && side.RankBefore is { } before && side.RankAfter is { } after && before != after)
        {
            CountUp(rank, before, after, count, start, value => FrenchFormat.Ordinal((int)Math.Round(value)));
        }

        if (Find<TextBlock>("Elo") is { } elo && Math.Round(side.EloBefore) != Math.Round(side.EloAfter))
        {
            CountUp(elo, side.EloBefore, side.EloAfter, count, start, value => value.ToString("0", CultureInfo.InvariantCulture));
        }

        var color = side.IsRankDown ? _lossColor : _gainColor;
        if (side.IsNewEntry && Find<FrameworkElement>("NewChip") is { } chip)
        {
            var scale = new ScaleTransform(0, 0);
            chip.RenderTransformOrigin = new Point(0.5, 0.5);
            chip.RenderTransform = scale;
            var spring = new ElasticEase { Oscillations = 2, Springiness = 4, EasingMode = EasingMode.EaseOut };
            Animate(scale, ScaleTransform.ScaleXProperty, 1, 800, spring, start);
            Animate(scale, ScaleTransform.ScaleYProperty, 1, 800, spring, start);
            Glow(chip, color, start + 200);
        }
        else if (Find<FrameworkElement>("RankMove") is { } move)
        {
            var shift = new TranslateTransform();
            var scale = new ScaleTransform();
            move.RenderTransformOrigin = new Point(0, 0.5);
            move.RenderTransform = new TransformGroup { Children = { scale, shift } };
            Animate(move, OpacityProperty, 1, 300, Ease.Out, start, 0);
            Animate(shift, TranslateTransform.YProperty, 0, 500, Ease.Back, start, side.IsRankDown ? -14 : 14);

            if (side.RankMove != 0)
            {
                var pop = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(start + count - 80) };
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(1.25, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120)), Ease.Out));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420)), Ease.StrongBack));
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
                Glow(move, color, start + count - 80);
            }
        }

        if (Find<FrameworkElement>("Change") is { } change)
        {
            var shift = new TranslateTransform();
            change.RenderTransform = shift;
            Animate(change, OpacityProperty, 1, 300, Ease.Out, start + 150, 0);
            Animate(shift, TranslateTransform.YProperty, 0, 450, Ease.Back, start + 150, side.IsGain ? 10 : -10);
        }
    }

    private static void Glow(FrameworkElement element, Color color, int delay)
    {
        var glow = new DropShadowEffect { Color = color, ShadowDepth = 0, BlurRadius = 14, Opacity = 0 };
        element.Effect = glow;
        var flash = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
        flash.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150)), Ease.Out));
        flash.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(450))));
        flash.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1300)), Ease.InOut));
        flash.Completed += (_, _) =>
        {
            if (ReferenceEquals(element.Effect, glow))
            {
                element.Effect = null;
            }
        };
        glow.BeginAnimation(DropShadowEffect.OpacityProperty, flash);
    }

    private static void CountUp(TextBlock text, double from, double to, int duration, int delay, Func<double, string> format)
    {
        var finalText = format(to);
        var clock = Stopwatch.StartNew();
        text.SetCurrentValue(TextBlock.TextProperty, format(from));

        void OnRendering(object? sender, EventArgs e)
        {
            var elapsed = clock.ElapsedMilliseconds - delay;
            if (elapsed < 0)
            {
                return;
            }

            var progress = Math.Min(1, elapsed / (double)duration);
            var eased = 1 - Math.Pow(1 - progress, 3);
            text.SetCurrentValue(TextBlock.TextProperty, progress >= 1 ? finalText : format(from + ((to - from) * eased)));
            if (progress >= 1)
            {
                CompositionTarget.Rendering -= OnRendering;
            }
        }

        CompositionTarget.Rendering += OnRendering;
    }

    private void HideVs(int duration)
    {
        _vsHidden = true;
        ClearShowdownIntro();
        Animate(VsAura, OpacityProperty, 0, duration, Ease.In);
        Animate(ShowdownBanner, OpacityProperty, 0, duration, Ease.In);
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
        ShowdownBanner.BeginAnimation(OpacityProperty, null);
        _bannerScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _bannerScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _stripTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        StopVsAura();
        ClearStage();
        ClearShowdownIntro();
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

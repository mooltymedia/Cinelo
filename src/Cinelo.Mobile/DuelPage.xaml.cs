using System.ComponentModel;
using Cinelo.Core.Localization;
using Cinelo.Services;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public partial class DuelPage : ContentPage, IDuelAnimator
{
    private readonly AppStartup _startup;
    private readonly IServiceProvider _services;
    private readonly ProfileSwitcher _profiles;
    private readonly MobileSettings _settings;
    private bool _isRankingOpen;
    private bool _isProfilesOpen;
    private bool _isSettingsOpen;
    private bool _isHistoryOpen;
    private bool _isStarting;
    private DuelSide _winner;
    private Task _animation = Task.CompletedTask;

    public DuelPage(DuelViewModel duel, AppStartup startup, ProfileSwitcher profiles, MobileSettings settings, IServiceProvider services)
    {
        Duel = duel;
        _startup = startup;
        _profiles = profiles;
        _settings = settings;
        _services = services;
        InitializeComponent();
        BindingContext = duel;
        duel.Animator = this;
        duel.PropertyChanged += OnDuelPropertyChanged;
        profiles.PropertyChanged += OnProfilesPropertyChanged;
    }

    public DuelViewModel Duel { get; }

    public Task PlayChoiceAsync(DuelSide winner)
    {
        _winner = winner;
        HapticFeedback.Default.Perform(HapticFeedbackType.Click);
        var (winnerCard, loserCard) = winner == DuelSide.Left ? (LeftCard, RightCard) : (RightCard, LeftCard);
        return _animation = Task.WhenAll(winnerCard.CelebrateAsync(), loserCard.LoseAsync());
    }

    public Task PlaySkipAsync() => _animation = Task.WhenAll(LeftCard.LeaveAsync(), RightCard.LeaveAsync());

    public Task PlayExclusionAsync(DuelSide side) => _animation = (side == DuelSide.Left ? LeftCard : RightCard).LeaveAsync();

    public Task ShowOutcomeAsync(DuelResultViewModel duel)
    {
        var (winnerCard, loserCard) = _winner == DuelSide.Left ? (LeftCard, RightCard) : (RightCard, LeftCard);
        winnerCard.ShowOutcome(duel.Winner);
        loserCard.ShowOutcome(duel.Loser);
        return Task.CompletedTask;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await StartAsync();
    }

    protected override bool OnBackButtonPressed()
    {
        if (!WelcomeLayer.IsVisible)
        {
            return base.OnBackButtonPressed();
        }

        _ = CloseWelcomeAsync();
        return true;
    }

    private async Task StartAsync()
    {
        if (_isStarting)
        {
            return;
        }

        _isStarting = true;
        StartupRetry.IsVisible = false;
        StartupIndicator.IsRunning = true;
        StartupMessage.Text = Strings.Status_PreparingMovies;
        try
        {
            await _startup.RunAsync();
            StartupPanel.IsVisible = false;
            _isProfilesOpen = false;
            _isHistoryOpen = false;
            if (_isRankingOpen || _isSettingsOpen)
            {
                _isRankingOpen = false;
                _isSettingsOpen = false;
                await Duel.ReloadAsync();
            }

            UpdateEmptyPanel();
            await ShowWelcomeAsync();
        }
        catch (Exception exception)
        {
            StartupIndicator.IsRunning = false;
            StartupMessage.Text = TextFormat.Fill(Strings.Common_Error, exception.Message);
            StartupRetry.IsVisible = true;
        }
        finally
        {
            _isStarting = false;
        }
    }

    private async void OnStartupRetryClicked(object? sender, EventArgs e) => await StartAsync();

    private async Task ShowWelcomeAsync()
    {
        if (WelcomeLayer.IsVisible || _settings.IsWelcomeSeen || !Duel.ShowsWelcome)
        {
            return;
        }

        WelcomeSheet.MaximumHeightRequest = Height * 0.88;
        WelcomeSheet.TranslationY = 480;
        WelcomeLayer.IsVisible = true;
        await Task.WhenAll(WelcomeShade.FadeToAsync(1, 180), WelcomeSheet.TranslateToAsync(0, 0, 240, Easing.CubicOut));
    }

    private async Task CloseWelcomeAsync()
    {
        _settings.IsWelcomeSeen = true;
        await Task.WhenAll(WelcomeShade.FadeToAsync(0, 160), WelcomeSheet.TranslateToAsync(0, WelcomeSheet.Height, 180, Easing.CubicIn));
        WelcomeLayer.IsVisible = false;
    }

    private async void OnWelcomeClicked(object? sender, EventArgs e) => await CloseWelcomeAsync();

    private async void OnWelcomeShadeTapped(object? sender, TappedEventArgs e) => await CloseWelcomeAsync();

    private void UpdateEmptyPanel()
    {
        var hasFailed = Duel.ErrorMessage.Length > 0;
        EmptyPanel.IsVisible = !StartupPanel.IsVisible && !Duel.HasDuel && !Duel.IsWorking && (hasFailed || Duel.HasNoMovies);
        EmptyMessage.Text = hasFailed ? $"{MobileTexts.SomethingWrong}\n{Duel.ErrorMessage}" : MobileTexts.NoDuel;
        EmptyButton.Text = hasFailed ? MobileTexts.Retry : MobileTexts.ShowExcluded;
    }

    private async void OnEmptyClicked(object? sender, EventArgs e)
    {
        if (Duel.ErrorMessage.Length > 0)
        {
            await Duel.ReloadAsync();
            return;
        }

        await OpenRankingAsync(RankingView.Excluded);
    }

    private void OnProfilesPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProfileSwitcher.Current))
        {
            Avatar.Show(_profiles.Current.Name, _profiles.Current.Kind);
        }
    }

    private async void OnProfileTapped(object? sender, TappedEventArgs e)
    {
        if (_isProfilesOpen || _isRankingOpen || _isSettingsOpen || Duel.IsWorking || StartupPanel.IsVisible)
        {
            return;
        }

        _isProfilesOpen = true;
        await Navigation.PushModalAsync(_services.GetRequiredService<ProfilesPage>());
    }

    private async void OnRankingTapped(object? sender, TappedEventArgs e) => await OpenRankingAsync(RankingView.Ranked);

    private async Task OpenRankingAsync(RankingView view)
    {
        if (_isRankingOpen || _isProfilesOpen || _isSettingsOpen || StartupPanel.IsVisible)
        {
            return;
        }

        _isRankingOpen = true;
        var page = _services.GetRequiredService<RankingPage>();
        page.Ranking.View = view;
        await Navigation.PushModalAsync(page);
    }

    private async void OnSettingsTapped(object? sender, TappedEventArgs e)
    {
        if (_isRankingOpen || _isProfilesOpen || _isSettingsOpen || Duel.IsWorking || StartupPanel.IsVisible)
        {
            return;
        }

        _isSettingsOpen = true;
        await Navigation.PushModalAsync(_services.GetRequiredService<SettingsPage>());
    }

    private async void OnHistoryTapped(object? sender, TappedEventArgs e)
    {
        if (_isHistoryOpen || _isRankingOpen || _isProfilesOpen || _isSettingsOpen || Duel.IsWorking || StartupPanel.IsVisible)
        {
            return;
        }

        _isHistoryOpen = true;
        await Navigation.PushModalAsync(new LastVotePage(Duel));
    }

    private async Task ShowErrorAsync(string message)
    {
        await _animation;
        LeftCard.Restore();
        RightCard.Restore();
        await DisplayAlertAsync(MobileTexts.SomethingWrong, message, Strings.Common_Close);
    }

    private async void OnDuelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DuelViewModel.IsWorking))
        {
            UpdateEmptyPanel();
            if (!Duel.IsWorking && Duel.HasDuel && Duel.ErrorMessage.Length > 0)
            {
                await ShowErrorAsync(Duel.ErrorMessage);
            }
        }

        if (e.PropertyName == nameof(DuelViewModel.Showdown))
        {
            _ = VersusAura.FadeToAsync(Duel.HasShowdown ? 1 : 0.45, 500);
        }

        if (e.PropertyName == nameof(DuelViewModel.RightMovie))
        {
            await VersusText.ScaleToAsync(1.25, 140, Easing.CubicOut);
            await VersusText.ScaleToAsync(1, 260, Easing.SpringOut);
        }
    }
}

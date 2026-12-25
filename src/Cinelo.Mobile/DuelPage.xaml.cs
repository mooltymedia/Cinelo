using System.ComponentModel;
using Cinelo.Core.Localization;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public partial class DuelPage : ContentPage, IDuelAnimator
{
    private readonly AppStartup _startup;
    private readonly IServiceProvider _services;
    private readonly ProfileSwitcher _profiles;
    private bool _isRankingOpen;
    private bool _isProfilesOpen;
    private bool _isSettingsOpen;
    private DuelSide _winner;

    public DuelPage(DuelViewModel duel, AppStartup startup, ProfileSwitcher profiles, IServiceProvider services)
    {
        Duel = duel;
        _startup = startup;
        _profiles = profiles;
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
        return Task.WhenAll(winnerCard.CelebrateAsync(), loserCard.LoseAsync());
    }

    public Task PlaySkipAsync() => Task.WhenAll(LeftCard.LeaveAsync(), RightCard.LeaveAsync());

    public Task PlayExclusionAsync(DuelSide side) => (side == DuelSide.Left ? LeftCard : RightCard).LeaveAsync();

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
        try
        {
            await _startup.RunAsync();
            StartupPanel.IsVisible = false;
            _isProfilesOpen = false;
            if (_isRankingOpen || _isSettingsOpen)
            {
                _isRankingOpen = false;
                _isSettingsOpen = false;
                await Duel.ReloadAsync();
            }
        }
        catch (Exception exception)
        {
            StartupIndicator.IsRunning = false;
            StartupMessage.Text = TextFormat.Fill(Strings.Common_Error, exception.Message);
        }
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

    private async void OnRankingTapped(object? sender, TappedEventArgs e)
    {
        if (_isRankingOpen || _isProfilesOpen || _isSettingsOpen || StartupPanel.IsVisible)
        {
            return;
        }

        _isRankingOpen = true;
        await Navigation.PushModalAsync(_services.GetRequiredService<RankingPage>());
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

    private async void OnHistoryTapped(object? sender, TappedEventArgs e) =>
        await Navigation.PushModalAsync(new LastVotePage(Duel));

    private async void OnDuelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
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

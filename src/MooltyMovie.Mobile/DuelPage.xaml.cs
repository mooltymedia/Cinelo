using System.ComponentModel;
using MooltyMovie.Core.Cloud;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Players;
using MooltyMovie.Services;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Mobile;

public partial class DuelPage : ContentPage, IDuelAnimator
{
    private const double CompactHeight = 700;
    private const double WelcomeButtonsHeight = 190;

    private readonly AppStartup _startup;
    private readonly IServiceProvider _services;
    private readonly ProfileSwitcher _profiles;
    private readonly MobileSettings _settings;
    private readonly MobileBackup _backup;
    private readonly MobileSync _sync;
    private readonly PlayersService _players;
    private CloudBackupEntry? _offered;
    private bool _isOffering;
    private bool _isRankingOpen;
    private bool _isProfilesOpen;
    private bool _isSettingsOpen;
    private bool _isHistoryOpen;
    private bool _isDevicesOpen;
    private bool _isStarting;
    private bool _isAskingPlayers;
    private DuelSide _winner;
    private Task _animation = Task.CompletedTask;

    public DuelPage(DuelViewModel duel, AppStartup startup, ProfileSwitcher profiles, MobileSettings settings, MobileBackup backup, MobileSync sync, PlayersService players, IServiceProvider services)
    {
        Duel = duel;
        _startup = startup;
        _profiles = profiles;
        _settings = settings;
        _backup = backup;
        _sync = sync;
        _players = players;
        _services = services;
        InitializeComponent();
        BindingContext = duel;
        duel.Animator = this;
        duel.PropertyChanged += OnDuelPropertyChanged;
        profiles.PropertyChanged += OnProfilesPropertyChanged;
        backup.Changed += (_, _) => Dispatcher.Dispatch(async () => await RefreshOfferAsync());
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

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (height <= 0)
        {
            return;
        }

        var isCompact = height < CompactHeight;
        var bottom = isCompact ? 8d : 14d;
        Body.Padding = new Thickness(16, isCompact ? 10 : 18, 16, bottom);
        VersusRow.Height = isCompact ? 40 : 56;
        SkipButton.Margin = new Thickness(0, isCompact ? 12 : 20, 0, 0);
    }

    protected override bool OnBackButtonPressed()
    {
        if (RestoreLayer.IsVisible)
        {
            return true;
        }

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
            _isDevicesOpen = false;
            if (_settings.IsWelcomeSeen)
            {
                WelcomeLayer.IsVisible = false;
            }

            if (_isRankingOpen || _isSettingsOpen)
            {
                _isRankingOpen = false;
                _isSettingsOpen = false;
                await Duel.ReloadAsync();
            }

            UpdateEmptyPanel();
            await OfferRestoreAsync();
            await ShowWelcomeAsync();
            await AskToShareScoresAsync();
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

    private async Task AskToShareScoresAsync()
    {
        if (_isAskingPlayers || !_players.IsAvailable || !_players.NeedsAnswer
            || WelcomeLayer.IsVisible || RestoreLayer.IsVisible || Navigation.ModalStack.Count > 0)
        {
            return;
        }

        _isAskingPlayers = true;
        try
        {
            var isShared = await DisplayAlertAsync(Strings.Players_ShareTitle, Strings.Players_Question, Strings.Players_Accept, Strings.Players_Decline);
            await _players.AnswerAsync(isShared);
            _ = Task.Run(() => _players.RefreshAsync());
        }
        finally
        {
            _isAskingPlayers = false;
        }
    }

    private async Task ShowWelcomeAsync()
    {
        if (WelcomeLayer.IsVisible || RestoreLayer.IsVisible || _settings.IsWelcomeSeen || !Duel.ShowsWelcome)
        {
            return;
        }

        WelcomeLinkButton.IsVisible = _sync.IsAvailable && !_sync.IsLinked;
        WelcomeScroll.MaximumHeightRequest = Math.Max(120, (Height * 0.88) - WelcomeButtonsHeight);
        WelcomeSheet.TranslationY = 480;
        WelcomeLayer.IsVisible = true;
        await Task.WhenAll(WelcomeShade.FadeToAsync(1, 180), WelcomeSheet.TranslateToAsync(0, 0, 240, Easing.CubicOut));
    }

    private async Task RefreshOfferAsync()
    {
        var isWithdrawn = RestoreLayer.IsVisible && !RestoreIndicator.IsVisible
            && (_offered is { } entry ? !_backup.Contains(entry) : !_backup.IsLocked);
        if (isWithdrawn)
        {
            _offered = null;
            RestoreLayer.IsVisible = false;
        }
        else if (await HasPlayedAsync())
        {
            return;
        }

        await OfferRestoreAsync();
        if (isWithdrawn)
        {
            await ShowWelcomeAsync();
        }
    }

    private async Task<bool> HasPlayedAsync()
    {
        try
        {
            return await _backup.CountDuelsAsync() > 0;
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
            return true;
        }
    }

    private async Task ShowRestoreAsync()
    {
        WelcomeLayer.IsVisible = false;
        RestoreSheet.InputTransparent = true;
        RestoreLayer.IsVisible = true;
        await Task.Delay(700);
        RestoreSheet.InputTransparent = false;
    }

    private async Task OfferRestoreAsync()
    {
        if (_isOffering || RestoreLayer.IsVisible || StartupPanel.IsVisible || Duel.IsWorking || Navigation.ModalStack.Count > 0)
        {
            return;
        }

        _isOffering = true;
        try
        {
            if (await _backup.FindToOfferAsync() is not { } entry)
            {
                if (await _backup.IsLockedToShowAsync())
                {
                    await ShowLockedBackupAsync();
                }

                return;
            }

            RestoreTitle.Text = MobileTexts.RestoreTitle;
            RestoreButton.Text = MobileTexts.RestoreAccept;
            var duelCount = await _backup.CountDuelsAsync();
            _offered = entry;
            RestoreMessage.Text = TextFormat.Fill(
                MobileTexts.RestoreMessage,
                MobileTexts.Profiles(entry.Info.ProfileCount),
                TextFormat.Count(entry.Info.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other),
                MobileTexts.Date(entry.Info.SavedAt));
            RestoreWarning.IsVisible = duelCount > 0;
            RestoreWarning.Text = TextFormat.Fill(MobileTexts.RestoreReplaces, TextFormat.Count(duelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other));
            RestoreDeclineButton.Text = duelCount > 0 ? MobileTexts.RestoreKeep : MobileTexts.RestoreDecline;
            await ShowRestoreAsync();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
        }
        finally
        {
            _isOffering = false;
        }
    }

    private async Task ShowLockedBackupAsync()
    {
        _offered = null;
        RestoreTitle.Text = MobileTexts.LockedTitle;
        RestoreMessage.Text = MobileTexts.LockedMessage;
        RestoreWarning.IsVisible = false;
        RestoreButton.Text = MobileTexts.Retry;
        RestoreDeclineButton.Text = MobileTexts.RestoreDecline;
        await ShowRestoreAsync();
    }

    private async Task RetryLockedBackupAsync()
    {
        SetRestoring(true);
        await Task.Delay(600);
        SetRestoring(false);
        await RefreshOfferAsync();
    }

    private async void OnRestoreClicked(object? sender, EventArgs e)
    {
        if (RestoreIndicator.IsVisible)
        {
            return;
        }

        if (_offered is not { } entry)
        {
            await RetryLockedBackupAsync();
            return;
        }

        SetRestoring(true);
        try
        {
            await _backup.RestoreAsync(entry);
            RestoreLayer.IsVisible = false;
        }
        catch (Exception exception)
        {
            RestoreLayer.IsVisible = false;
            await DisplayAlertAsync(MobileTexts.SomethingWrong, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }
        finally
        {
            SetRestoring(false);
        }
    }

    private void SetRestoring(bool isRestoring)
    {
        RestoreIndicator.IsVisible = RestoreIndicator.IsRunning = isRestoring;
        RestoreButton.IsEnabled = RestoreDeclineButton.IsEnabled = !isRestoring;
    }

    private async void OnRestoreDeclined(object? sender, EventArgs e)
    {
        if (_offered is null)
        {
            _backup.DeclineLocked();
        }
        else
        {
            _backup.Decline();
        }

        RestoreLayer.IsVisible = false;
        await ShowWelcomeAsync();
        await AskToShareScoresAsync();
    }

    private async Task CloseWelcomeAsync()
    {
        _settings.IsWelcomeSeen = true;
        await Task.WhenAll(WelcomeShade.FadeToAsync(0, 160), WelcomeSheet.TranslateToAsync(0, WelcomeSheet.Height, 180, Easing.CubicIn));
        WelcomeLayer.IsVisible = false;
        await AskToShareScoresAsync();
    }

    private async void OnWelcomeClicked(object? sender, EventArgs e) => await CloseWelcomeAsync();

    private async void OnWelcomeLinkClicked(object? sender, EventArgs e)
    {
        if (_isDevicesOpen)
        {
            return;
        }

        _isDevicesOpen = true;
        var page = _services.GetRequiredService<DevicesPage>();
        page.StartsWithScan = true;
        await Navigation.PushModalAsync(page);
    }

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
            Avatar.Show(_profiles.Current.Name);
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
            else if (!Duel.IsWorking && !_settings.IsBackupAnswered)
            {
                await OfferRestoreAsync();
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

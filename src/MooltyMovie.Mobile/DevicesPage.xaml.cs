using System.ComponentModel;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Profiles;
using MooltyMovie.Core.Sync;
using MooltyMovie.Services;

namespace MooltyMovie.Mobile;

public partial class DevicesPage : ContentPage
{
    private readonly DeviceLinkViewModel _link;
    private readonly ProfileSwitcher _profiles;
    private readonly MobileSettings _settings;
    private QrScannerView? _camera;
    private string _lastScan = string.Empty;
    private bool _hasStarted;
    private bool _hasAskedCamera;
    private bool _hasJoined;
    private bool _isClosing;

    public DevicesPage(DeviceLinkViewModel link, ProfileSwitcher profiles, MobileSettings settings)
    {
        ArgumentNullException.ThrowIfNull(link);

        _link = link;
        _profiles = profiles;
        _settings = settings;
        InitializeComponent();
        CodeEntry.Keyboard = Keyboard.Create(KeyboardFlags.CapitalizeCharacter);
        BindingContext = link;
        UpdateView();
    }

    public bool StartsWithScan { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_hasStarted)
        {
            return;
        }

        _hasStarted = true;
        _link.PropertyChanged += OnLinkPropertyChanged;
        _profiles.PropertyChanged += OnProfilesPropertyChanged;
        if (Window is { } window)
        {
            window.Stopped += OnWindowStopped;
            window.Resumed += OnWindowResumed;
        }

        if (StartsWithScan && !_link.IsLinked)
        {
            _link.ShowJoinCommand.Execute(null);
        }
        else
        {
            await _link.OpenAsync();
        }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    private async Task CloseAsync()
    {
        if (_isClosing || (_link.IsBusy && _link.IsPlacePage))
        {
            return;
        }

        if (_link.IsLeavePage && !_link.IsBusy)
        {
            _link.ShowLinkedCommand.Execute(null);
            return;
        }

        _isClosing = true;
        StopCamera();
        _link.PropertyChanged -= OnLinkPropertyChanged;
        _profiles.PropertyChanged -= OnProfilesPropertyChanged;
        if (Window is { } window)
        {
            window.Stopped -= OnWindowStopped;
            window.Resumed -= OnWindowResumed;
        }

        _link.Close();
        await Navigation.PopModalAsync();
    }

    private async void OnLinkPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(DeviceLinkViewModel.Page):
                await ChangePageAsync();
                break;
            case nameof(DeviceLinkViewModel.Message) when _link.IsLinkedPage && _link.Message.Length > 0:
                _settings.IsWelcomeSeen = true;
                _settings.IsBackupAnswered = true;
                HapticFeedback.Default.Perform(HapticFeedbackType.Click);
                break;
            case nameof(DeviceLinkViewModel.IsBusy):
                await UpdateCameraAsync();
                break;
        }

        UpdateView();
    }

    private async Task ChangePageAsync()
    {
        switch (_link.Page)
        {
            case DeviceLinkPage.None:
                await CloseAsync();
                return;
            case DeviceLinkPage.Join:
                _hasJoined = true;
                _lastScan = string.Empty;
                break;
            case DeviceLinkPage.Invite:
                _hasJoined = false;
                break;
            case DeviceLinkPage.Place:
                ShowPlacements();
                break;
        }

        await UpdateCameraAsync();
    }

    private void UpdateView()
    {
        var isJustJoined = _link.IsLinkedPage && _link.Message.Length > 0 && _hasJoined;
        CodePanel.IsVisible = _link.Qr is not null;
        MessageLabel.IsVisible = _link.Message.Length > 0;
        ErrorLabel.IsVisible = _link.ErrorMessage.Length > 0;
        StatusDot.Fill = new SolidColorBrush(Color.FromArgb(_link.IsWaiting ? "#F5A623" : "#6CCB8B"));
        ProfileChoice.IsVisible = isJustJoined && _profiles.Profiles.Count > 1;
        PlayButton.IsVisible = isJustJoined && _profiles.Profiles.Count == 1;
        LinkedActions.IsVisible = _link.IsLinkedPage && !isJustJoined;
        if (ProfileChoice.IsVisible)
        {
            ShowProfiles();
        }
    }

    private void OnProfilesPropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateView();

    private void ShowProfiles()
    {
        ProfileCards.Clear();
        foreach (var profile in _profiles.Profiles)
        {
            var card = new ProfileCard(profile, false) { CanEdit = false };
            card.Selected += OnProfileSelected;
            ProfileCards.Add(card);
        }
    }

    private async void OnProfileSelected(object? sender, Profile profile)
    {
        if (_isClosing)
        {
            return;
        }

        try
        {
            await _profiles.SwitchAsync(profile);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(MobileTexts.SomethingWrong, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }

        await CloseAsync();
    }

    private void ShowPlacements()
    {
        Placements.Clear();
        foreach (var placement in _link.Placements)
        {
            var group = new VerticalStackLayout { Spacing = 8 };
            group.Add(new Label { Text = placement.Title, FontFamily = "OpenSansSemibold", FontSize = 16 });
            var buttons = new List<(Button Button, PlacementOption Option)>();
            foreach (var option in placement.Options)
            {
                var button = new Button { Text = option.Label, LineBreakMode = LineBreakMode.WordWrap, AutomationId = $"Place{buttons.Count}" };
                button.Clicked += (_, _) =>
                {
                    placement.Selected = option;
                    foreach (var (other, otherOption) in buttons)
                    {
                        other.BorderColor = Color.FromArgb(otherOption == option ? "#F5A623" : "#263A52");
                        other.BackgroundColor = Color.FromArgb(otherOption == option ? "#2B2415" : "#142131");
                    }
                };
                buttons.Add((button, option));
                group.Add(button);
            }

            Placements.Add(group);
        }
    }

    private async Task UpdateCameraAsync()
    {
        if (!_link.IsJoinPage || _link.IsBusy || _isClosing || !QrScannerView.IsSupported)
        {
            StopCamera();
            return;
        }

        if (_camera is null)
        {
            var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
            if (status != PermissionStatus.Granted && !_hasAskedCamera)
            {
                _hasAskedCamera = true;
                status = await Permissions.RequestAsync<Permissions.Camera>();
            }

            if (_isClosing || !_link.IsJoinPage)
            {
                return;
            }

            CameraRefused.IsVisible = status != PermissionStatus.Granted;
            CameraBox.IsVisible = status == PermissionStatus.Granted;
            if (status != PermissionStatus.Granted || _camera is not null)
            {
                return;
            }

            _camera = new QrScannerView();
            _camera.Scanned += OnScanned;
            CameraHost.Content = _camera;
        }

        CameraBox.IsVisible = true;
        _camera.IsScanning = true;
    }

    private void StopCamera()
    {
        if (_camera is { } camera)
        {
            camera.IsScanning = false;
        }
    }

    private void OnScanned(object? sender, string text)
    {
        if (text == _lastScan || _link.IsBusy || !_link.IsJoinPage)
        {
            return;
        }

        _lastScan = text;
        if (InviteCode.FromQrText(text) is not { } code)
        {
            return;
        }

        HapticFeedback.Default.Perform(HapticFeedbackType.Click);
        _link.JoinCode = InviteCode.Format(code);
        if (_link.RequestJoinCommand.CanExecute(null))
        {
            _link.RequestJoinCommand.Execute(null);
        }
    }

    private void OnWindowStopped(object? sender, EventArgs e) => StopCamera();

    private async void OnWindowResumed(object? sender, EventArgs e) => await UpdateCameraAsync();

    private void OnOpenSystemSettingsClicked(object? sender, EventArgs e) => AppInfo.Current.ShowSettingsUI();

    private async void OnPlayClicked(object? sender, EventArgs e) => await CloseAsync();

    private async void OnBackTapped(object? sender, TappedEventArgs e) => await CloseAsync();
}

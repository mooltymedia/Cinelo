using System.ComponentModel;
using Cinelo.Core.Exchange;
using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;
using Cinelo.Core.Sync;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public partial class ProfilesPage : ContentPage
{
    private readonly ProfileSwitcher _switcher;
    private readonly DuelViewModel _duel;
    private readonly IProfileExchange _exchange;
    private readonly ProfileFileTransfer _transfer;
    private readonly DeviceLinkViewModel _link;
    private readonly MobileSync _sync;
    private readonly IServiceProvider _services;
    private Profile? _edited;
    private bool _isBusy;
    private TaskCompletionSource<bool>? _confirmation;

    public ProfilesPage(ProfileSwitcher switcher, DuelViewModel duel, IProfileExchange exchange, ProfileFileTransfer transfer, DeviceLinkViewModel link, MobileSync sync, IServiceProvider services)
    {
        _link = link;
        _sync = sync;
        _services = services;
        _exchange = exchange;
        _transfer = transfer;
        _switcher = switcher;
        _duel = duel;
        InitializeComponent();
        BindingContext = duel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _link.PropertyChanged += OnLinkChanged;
        _sync.Applied += OnRemoteChangesApplied;
        ShowDevices();
        await RunAsync(async () =>
        {
            await _switcher.RefreshAsync(_switcher.Current.Id);
            ShowCards();
        });
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _link.PropertyChanged -= OnLinkChanged;
        _sync.Applied -= OnRemoteChangesApplied;
    }

    private void OnLinkChanged(object? sender, PropertyChangedEventArgs e) => ShowDevices();

    private void OnRemoteChangesApplied(object? sender, EventArgs e) => ShowCards();

    private void ShowDevices()
    {
        DevicesCard.IsVisible = _link.IsAvailable;
        DevicesTitle.Text = _link.IsLinked ? Strings.Devices_LinkedDevices : Strings.Devices_Title;
        DevicesHint.Text = _link.IsLinked ? _link.Status : MobileTexts.LinkHint;
        LinkButtons.IsVisible = !_link.IsLinked;
        ManageButton.IsVisible = _link.IsLinked;
        ImportButton.IsVisible = !_link.IsLinked;
        TransferButtons.ColumnSpacing = _link.IsLinked ? 0 : 10;
        TransferButtons.ColumnDefinitions[1].Width = _link.IsLinked ? new GridLength(0) : GridLength.Star;
    }

    private async void OnScanCodeClicked(object? sender, EventArgs e) => await OpenDevicesAsync(true);

    private async void OnDevicesClicked(object? sender, EventArgs e) => await OpenDevicesAsync(false);

    private Task OpenDevicesAsync(bool startsWithScan) => RunAsync(() =>
    {
        var page = _services.GetRequiredService<DevicesPage>();
        page.StartsWithScan = startsWithScan;
        return Navigation.PushModalAsync(page);
    });

    protected override bool OnBackButtonPressed()
    {
        if (_confirmation is not null)
        {
            CompleteConfirmation(false);
            return true;
        }

        if (!SheetLayer.IsVisible)
        {
            return base.OnBackButtonPressed();
        }

        _ = CloseSheetAsync();
        return true;
    }

    private void ShowCards()
    {
        Cards.Clear();
        foreach (var profile in _switcher.Profiles)
        {
            var card = new ProfileCard(profile, profile.Id == _switcher.Current.Id);
            card.Selected += OnProfileSelected;
            card.EditRequested += OnEditRequested;
            Cards.Add(card);
        }

        ProgressTitle.Text = TextFormat.Fill(MobileTexts.Progress, _switcher.Current.Name);
        TransferHint.Text = TextFormat.Fill(MobileTexts.TransferHint, $"\"{_switcher.Current.Name}\"");
        UpdateProgress();
    }

    private void UpdateProgress()
    {
        int[] parts =
        [
            _duel.ReliableCount,
            _duel.StableCount - _duel.ReliableCount,
            _duel.RankedCount - _duel.StableCount,
            Math.Max(1, _duel.PlayableCount) - _duel.RankedCount,
        ];
        ProgressTrack.ColumnDefinitions = [.. parts.Select(part => new ColumnDefinition(new GridLength(Math.Max(0, part), GridUnitType.Star)))];
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        try
        {
            await action();
        }
        catch (ProfileFileException exception)
        {
            await DisplayAlertAsync(Strings.Exchange_Import, exception.Message, Strings.Common_Close);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(Strings.Profiles_Title, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async void OnProfileSelected(object? sender, Profile profile) => await RunAsync(async () =>
    {
        await _switcher.SwitchAsync(profile);
        await Navigation.PopModalAsync();
    });

    private async void OnEditRequested(object? sender, Profile profile) => await RunAsync(() => OpenSheetAsync(profile));

    private async void OnAddClicked(object? sender, EventArgs e) => await RunAsync(() => OpenSheetAsync(null));

    private async void OnExportClicked(object? sender, EventArgs e) =>
        await RunAsync(() => WaitForAsync(_transfer.ShareAsync(_switcher.Current, new Rect(Width / 2, Height / 2, 1, 1))));

    private async void OnImportClicked(object? sender, EventArgs e) => await RunAsync(async () =>
    {
        if (await _transfer.PickAsync() is not { } file)
        {
            return;
        }

        if (await _exchange.FindExistingAsync(file) is { } existing
            && !await ConfirmAsync(
                TextFormat.Fill(
                    Strings.Exchange_ConfirmReplace,
                    existing.Name,
                    CountDuels(existing),
                    TextFormat.Count(file.DecidedDuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other)),
                MobileTexts.Replace,
                existing.DuelCount > 0))
        {
            return;
        }

        await WaitForAsync(Task.Run(() => _switcher.PrepareImportAsync(file)));
        await _switcher.CompleteImportAsync();
        ShowCards();
    });

    private async Task WaitForAsync(Task work)
    {
        var hint = TransferHint.Text;
        TransferHint.Text = MobileTexts.PleaseWait;
        try
        {
            await work;
        }
        finally
        {
            TransferHint.Text = hint;
        }
    }

    private async void OnBackTapped(object? sender, TappedEventArgs e) => await RunAsync(() => Navigation.PopModalAsync());

    private async Task OpenSheetAsync(Profile? profile)
    {
        _edited = profile;
        SheetTitle.Text = profile?.Name ?? Strings.Profiles_New;
        NameEntry.Text = profile?.Name ?? string.Empty;
        ChildSwitch.IsToggled = profile?.Kind == ProfileKind.Child;
        ResetButton.IsVisible = profile?.DuelCount > 0;
        DeleteButton.IsVisible = profile is not null && _switcher.Profiles.Count > 1;
        ShowError(null);
        UpdateAvatar();
        Sheet.TranslationY = 420;
        SheetLayer.IsVisible = true;
        await Task.WhenAll(Shade.FadeToAsync(1, 180), Sheet.TranslateToAsync(0, 0, 240, Easing.CubicOut));
    }

    private async Task CloseSheetAsync()
    {
        await NameEntry.HideSoftInputAsync(CancellationToken.None);
        await Task.WhenAll(Shade.FadeToAsync(0, 160), Sheet.TranslateToAsync(0, Sheet.Height, 180, Easing.CubicIn));
        SheetLayer.IsVisible = false;
    }

    private void ShowError(string? message)
    {
        SheetError.Text = message;
        SheetError.IsVisible = message is not null;
    }

    private void UpdateAvatar() => SheetAvatar.Show(NameEntry.Text ?? string.Empty, SelectedKind);

    private ProfileKind SelectedKind => ChildSwitch.IsToggled ? ProfileKind.Child : ProfileKind.General;

    private void OnNameChanged(object? sender, TextChangedEventArgs e)
    {
        ShowError(null);
        UpdateAvatar();
    }

    private void OnChildToggled(object? sender, ToggledEventArgs e) => UpdateAvatar();

    private void OnChildTapped(object? sender, TappedEventArgs e) => ChildSwitch.IsToggled = !ChildSwitch.IsToggled;

    private async void OnShadeTapped(object? sender, TappedEventArgs e) => await RunAsync(CloseSheetAsync);

    private async void OnCancelClicked(object? sender, EventArgs e) => await RunAsync(CloseSheetAsync);

    private async void OnSaveClicked(object? sender, EventArgs e) => await RunAsync(async () =>
    {
        var name = NameEntry.Text ?? string.Empty;
        var kind = SelectedKind;
        if (_switcher.FindError(_edited, name) is { } error)
        {
            ShowError(error);
            return;
        }

        if (_edited is not { } profile)
        {
            await _switcher.AddAsync(name, kind);
        }
        else
        {
            if (kind == ProfileKind.Child && profile.Kind != ProfileKind.Child && profile.DuelCount > 0
                && !await ConfirmAsync(TextFormat.Fill(Strings.Profiles_ConfirmChild, profile.Name, CountDuels(profile)), MobileTexts.Continue, false))
            {
                return;
            }

            await _switcher.UpdateAsync(profile, name, kind);
        }

        ShowCards();
        await CloseSheetAsync();
    });

    private async void OnResetClicked(object? sender, EventArgs e) => await RunAsync(async () =>
    {
        if (_edited is not { } profile
            || !await ConfirmAsync(TextFormat.Fill(MobileTexts.ResetWarning, $"\"{profile.Name}\"", CountDuels(profile)), MobileTexts.ResetAccept, true, MobileTexts.ResetTitle))
        {
            return;
        }

        await _switcher.ResetAsync(profile);
        ShowCards();
        await CloseSheetAsync();
    });

    private async void OnDeleteClicked(object? sender, EventArgs e) => await RunAsync(async () =>
    {
        if (_edited is not { } profile
            || !await ConfirmAsync(TextFormat.Fill(Strings.Profiles_ConfirmDelete_One, $"\"{profile.Name}\" ({CountDuels(profile)})"), MobileTexts.Delete, true))
        {
            return;
        }

        await _switcher.DeleteAsync(profile);
        ShowCards();
        await CloseSheetAsync();
    });

    private async Task<bool> ConfirmAsync(string message, string accept, bool isDestructive, string? title = null)
    {
        await NameEntry.HideSoftInputAsync(CancellationToken.None);
        ConfirmTitle.Text = title;
        ConfirmTitle.IsVisible = title is not null;
        ConfirmText.Text = message;
        ConfirmButton.Text = accept;
        ConfirmButton.BackgroundColor = Color.FromArgb(isDestructive ? "#C9423A" : "#E5A00D");
        ConfirmButton.TextColor = isDestructive ? Colors.White : Color.FromArgb("#2A1E00");
        _confirmation = new TaskCompletionSource<bool>();
        ConfirmLayer.IsVisible = true;
        return await _confirmation.Task;
    }

    private void CompleteConfirmation(bool isAccepted)
    {
        var confirmation = _confirmation;
        _confirmation = null;
        ConfirmLayer.IsVisible = false;
        confirmation?.TrySetResult(isAccepted);
    }

    private void OnConfirmCancelled(object? sender, EventArgs e) => CompleteConfirmation(false);

    private void OnConfirmAccepted(object? sender, EventArgs e) => CompleteConfirmation(true);

    private static string CountDuels(Profile profile) =>
        TextFormat.Count(profile.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other);
}

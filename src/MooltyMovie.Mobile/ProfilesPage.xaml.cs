using System.ComponentModel;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Profiles;
using MooltyMovie.Core.Sync;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Mobile;

public partial class ProfilesPage : ContentPage
{
    private readonly ProfileSwitcher _switcher;
    private readonly DuelViewModel _duel;
    private readonly DeviceLinkViewModel _link;
    private readonly MobileSync _sync;
    private readonly IServiceProvider _services;
    private Profile? _edited;
    private MovieSelection _selection;
    private bool _isBusy;
    private TaskCompletionSource<bool>? _confirmation;

    public ProfilesPage(ProfileSwitcher switcher, DuelViewModel duel, DeviceLinkViewModel link, MobileSync sync, IServiceProvider services)
    {
        _link = link;
        _sync = sync;
        _services = services;
        _switcher = switcher;
        _duel = duel;
        InitializeComponent();
        CreateSelectionTabs();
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

    private async void OnBackTapped(object? sender, TappedEventArgs e) => await RunAsync(() => Navigation.PopModalAsync());

    private async Task OpenSheetAsync(Profile? profile)
    {
        _edited = profile;
        SheetTitle.Text = profile?.Name ?? Strings.Profiles_New;
        NameEntry.Text = profile?.Name ?? string.Empty;
        var erasedDuelCount = profile is null ? 0 : await _switcher.CountErasedDuelsAsync(profile);
        UndoResetButton.IsVisible = erasedDuelCount > 0;
        UndoResetButton.Text = TextFormat.Fill(
            Strings.Profiles_UndoReset, TextFormat.Count(erasedDuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other));
        ResetButton.IsVisible = profile?.DuelCount > 0;
        ShowSelection(profile?.MovieSelection ?? MovieSelections.ForLanguage(TextFormat.Language));
        DeleteButton.IsVisible = profile is not null && _switcher.Profiles.Count > 1;
        ShowError(null);
        UpdateAvatar();
        Sheet.TranslationY = 420;
        SheetLayer.IsVisible = true;
        await Task.WhenAll(Shade.FadeToAsync(1, 180), Sheet.TranslateToAsync(0, 0, 240, Easing.CubicOut));
    }

    private void CreateSelectionTabs()
    {
        foreach (var (selection, column) in MovieSelections.All.Select((selection, index) => (selection, index)))
        {
            var tab = new Button
            {
                AutomationId = $"Selection{selection}",
                Text = MovieSelections.DisplayName(selection),
                CommandParameter = selection,
                BorderWidth = 0,
                CornerRadius = 9,
                FontSize = 13,
                HeightRequest = 44,
                Padding = new Thickness(4, 0),
            };
            tab.Clicked += (_, _) => ShowSelection(selection);
            SelectionTabs.Add(tab, column);
        }
    }

    private void ShowSelection(MovieSelection selection)
    {
        _selection = selection;
        SelectionHint.Text = MovieSelections.Description(selection);
        foreach (var tab in SelectionTabs.Children.OfType<Button>())
        {
            var isSelected = Equals(tab.CommandParameter, selection);
            tab.BackgroundColor = isSelected ? Color.FromArgb("#F5A623") : Colors.Transparent;
            tab.TextColor = isSelected ? Color.FromArgb("#2A1E00") : Colors.White;
            SemanticProperties.SetDescription(tab, isSelected ? $"{tab.Text}, {Strings.Selection_Selected}" : tab.Text);
        }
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

    private void UpdateAvatar() => SheetAvatar.Show(NameEntry.Text ?? string.Empty);

    private void OnNameChanged(object? sender, TextChangedEventArgs e)
    {
        ShowError(null);
        UpdateAvatar();
    }

    private async void OnShadeTapped(object? sender, TappedEventArgs e) => await RunAsync(CloseSheetAsync);

    private async void OnCancelClicked(object? sender, EventArgs e) => await RunAsync(CloseSheetAsync);

    private async void OnSaveClicked(object? sender, EventArgs e) => await RunAsync(async () =>
    {
        var name = NameEntry.Text ?? string.Empty;
        if (_switcher.FindError(_edited, name) is { } error)
        {
            ShowError(error);
            return;
        }

        if (_edited is not { } profile)
        {
            await _switcher.AddAsync(name, _selection);
        }
        else
        {
            await _switcher.UpdateAsync(profile, name, _selection);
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

    private async void OnUndoResetClicked(object? sender, EventArgs e) => await RunAsync(async () =>
    {
        if (_edited is not { } profile)
        {
            return;
        }

        await _switcher.UndoResetAsync(profile);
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
        ConfirmButton.BackgroundColor = Color.FromArgb(isDestructive ? "#C9423A" : "#F5A623");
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

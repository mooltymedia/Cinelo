using Cinelo.Core.Cloud;
using Cinelo.Core.Localization;
using Cinelo.Core.Tmdb;
using Cinelo.Services;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public partial class SettingsPage : ContentPage
{
    private readonly MobileSettings _settings;
    private readonly MobileBackup _backup;
    private readonly PosterUpdater _posters;
    private readonly TmdbKeyViewModel _key;
    private CloudBackupEntry? _otherBackup;
    private bool _isAboutOpen;

    public SettingsPage(MobileSettings settings, MobileBackup backup, PosterUpdater posters, ITmdbClient tmdbClient)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        _backup = backup;
        _posters = posters;
        _key = new TmdbKeyViewModel(tmdbClient, settings.TmdbKey);
        InitializeComponent();
        KeyEntry.Text = settings.TmdbKey;
        OfficialPostersSwitch.IsToggled = settings.OfficialPosters;
        ShowKeyStatus();
        _key.PropertyChanged += (_, _) => ShowKeyStatus();
        SoundsSwitch.IsToggled = settings.Sounds;
        StatsSwitch.IsToggled = settings.DuelStats;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isAboutOpen = false;
        _posters.StatusChanged += OnPostersStatusChanged;
        ShowPostersStatus();
        ShowBackup();
        await _backup.SaveAsync();
        ShowBackup();
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        _posters.StatusChanged -= OnPostersStatusChanged;
        await SaveKeyAsync();
    }

    private async Task SaveKeyAsync()
    {
        var value = _key.Value.Trim();
        if (value == _settings.TmdbKey)
        {
            return;
        }

        try
        {
            await _settings.SaveTmdbKeyAsync(value);
            _posters.Start();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(MobileTexts.SomethingWrong, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }
    }

    private void ShowKeyStatus()
    {
        KeyStatus.Text = _key.Status;
        KeyStatus.IsVisible = _key.Status.Length > 0;
        KeyStatus.TextColor = Color.FromArgb(_key.IsValid switch
        {
            true => "#6CCB8B",
            false => "#E06C6C",
            _ => "#9A9AA8",
        });
        TestKeyButton.IsEnabled = _key.TestCommand.CanExecute(null);
    }

    private void OnPostersStatusChanged(object? sender, EventArgs e) => ShowPostersStatus();

    private void ShowPostersStatus()
    {
        PostersStatus.Text = _posters.Status;
        PostersStatus.IsVisible = _posters.Status.Length > 0;
    }

    private void OnKeyChanged(object? sender, TextChangedEventArgs e) => _key.Value = e.NewTextValue ?? string.Empty;

    private void OnShowKeyClicked(object? sender, EventArgs e)
    {
        KeyEntry.IsPassword = !KeyEntry.IsPassword;
        ShowKeyButton.Text = KeyEntry.IsPassword ? Strings.Settings_ShowApiKey : Strings.Settings_HideApiKey;
    }

    private async void OnTestKeyClicked(object? sender, EventArgs e)
    {
        await KeyEntry.HideSoftInputAsync(CancellationToken.None);
        if (!_key.TestCommand.CanExecute(null))
        {
            return;
        }

        await _key.TestCommand.ExecuteAsync(null);
        if (_key.IsValid == true)
        {
            await SaveKeyAsync();
        }
    }

    private async void OnCreateKeyTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            await Launcher.Default.OpenAsync(TmdbClient.ApiKeyPageUrl);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(MobileTexts.SomethingWrong, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }
    }

    private void OnOfficialPostersTapped(object? sender, TappedEventArgs e) => OfficialPostersSwitch.IsToggled = !OfficialPostersSwitch.IsToggled;

    private void OnOfficialPostersToggled(object? sender, ToggledEventArgs e)
    {
        if (_settings.OfficialPosters == e.Value)
        {
            return;
        }

        _settings.OfficialPosters = e.Value;
        if (e.Value)
        {
            _posters.Start();
        }
    }

    private void ShowBackup()
    {
        BackupCard.IsVisible = _backup.IsSupported;
        if (!_backup.IsSupported)
        {
            return;
        }

        BackupStatus.Text = _backup.IsFull
            ? MobileTexts.BackupFull
            : _backup.Own is { } own ? TextFormat.Fill(MobileTexts.BackupDate, MobileTexts.Date(own.SavedAt)) : MobileTexts.BackupNever;
        _otherBackup = _backup.Other;
        BackupRestoreButton.IsVisible = _otherBackup is not null;
        if (_otherBackup is { } other)
        {
            BackupRestoreButton.Text = TextFormat.Fill(MobileTexts.BackupOther, MobileTexts.Date(other.Info.SavedAt));
        }
    }

    private async void OnBackupRestoreClicked(object? sender, EventArgs e)
    {
        if (_otherBackup is not { } entry || !BackupRestoreButton.IsEnabled)
        {
            return;
        }

        BackupRestoreButton.IsEnabled = false;
        try
        {
            var duelCount = await _backup.CountDuelsAsync();
            var message = TextFormat.Fill(
                MobileTexts.RestoreMessage,
                MobileTexts.Profiles(entry.Info.ProfileCount),
                TextFormat.Count(entry.Info.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other),
                MobileTexts.Date(entry.Info.SavedAt));
            var warning = TextFormat.Fill(MobileTexts.RestoreReplaces, TextFormat.Count(duelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other));
            if (await DisplayAlertAsync(MobileTexts.Backup, $"{message}\n\n{warning}", MobileTexts.RestoreAccept, Strings.Common_Cancel))
            {
                await _backup.RestoreAsync(entry);
                ShowBackup();
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(MobileTexts.SomethingWrong, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }
        finally
        {
            BackupRestoreButton.IsEnabled = true;
        }
    }

    private async void OnAboutClicked(object? sender, EventArgs e)
    {
        if (_isAboutOpen)
        {
            return;
        }

        _isAboutOpen = true;
        await Navigation.PushModalAsync(new AboutPage());
    }

    private void OnSoundsTapped(object? sender, TappedEventArgs e) => SoundsSwitch.IsToggled = !SoundsSwitch.IsToggled;

    private void OnStatsTapped(object? sender, TappedEventArgs e) => StatsSwitch.IsToggled = !StatsSwitch.IsToggled;

    private void OnSoundsToggled(object? sender, ToggledEventArgs e)
    {
        if (_settings.Sounds != e.Value)
        {
            _settings.Sounds = e.Value;
        }
    }

    private void OnStatsToggled(object? sender, ToggledEventArgs e)
    {
        if (_settings.DuelStats != e.Value)
        {
            _settings.DuelStats = e.Value;
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e) => await Navigation.PopModalAsync();
}

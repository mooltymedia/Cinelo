using Cinelo.Core.Backup;
using Cinelo.Core.Localization;
using Cinelo.Services;

namespace Cinelo.Mobile;

public partial class SettingsPage : ContentPage
{
    private readonly MobileSettings _settings;
    private readonly MobileBackup _backup;
    private CloudBackupEntry? _otherBackup;
    private bool _isAboutOpen;

    public SettingsPage(MobileSettings settings, MobileBackup backup)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        _backup = backup;
        InitializeComponent();
        SoundsSwitch.IsToggled = settings.Sounds;
        StatsSwitch.IsToggled = settings.DuelStats;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isAboutOpen = false;
        ShowBackup();
        await _backup.SaveAsync();
        ShowBackup();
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

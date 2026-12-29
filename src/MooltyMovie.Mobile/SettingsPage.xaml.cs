using MooltyMovie.Core.Cloud;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Players;
using MooltyMovie.Services;

namespace MooltyMovie.Mobile;

public partial class SettingsPage : ContentPage
{
    private readonly MobileSettings _settings;
    private readonly MobileBackup _backup;
    private readonly PlayersService _players;
    private CloudBackupEntry? _otherBackup;
    private bool _isAboutOpen;

    public SettingsPage(MobileSettings settings, MobileBackup backup, PlayersService players)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        _backup = backup;
        _players = players;
        InitializeComponent();
        SoundsSwitch.IsToggled = settings.Sounds;
        PlayersCard.IsVisible = players.IsAvailable;
        PlayersSwitch.IsToggled = players.IsShared;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isAboutOpen = false;
        _backup.Changed -= OnBackupChanged;
        _backup.Changed += OnBackupChanged;
        ShowBackup();
        await _backup.SaveAsync();
        ShowBackup();
    }

    protected override void OnDisappearing()
    {
        _backup.Changed -= OnBackupChanged;
        base.OnDisappearing();
    }

    private void OnBackupChanged(object? sender, EventArgs e) => Dispatcher.Dispatch(ShowBackup);

    private void ShowBackup()
    {
        BackupCard.IsVisible = _backup.IsSupported;
        if (!_backup.IsSupported)
        {
            return;
        }

        BackupHintLabel.IsVisible = !_backup.IsPaused;
        BackupStatus.Text = _backup.IsPaused
            ? MobileTexts.BackupPaused
            : _backup.IsFull
            ? MobileTexts.BackupFull
            : _backup.Own is { } own ? TextFormat.Fill(MobileTexts.BackupDate, MobileTexts.Date(own.SavedAt)) : MobileTexts.BackupNever;
        BackupEraseButton.IsVisible = _backup.HasCopies;
        BackupResumeButton.IsVisible = _backup.IsPaused;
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

    private async void OnBackupEraseClicked(object? sender, EventArgs e)
    {
        if (!BackupEraseButton.IsEnabled)
        {
            return;
        }

        BackupEraseButton.IsEnabled = false;
        try
        {
            if (await DisplayAlertAsync(MobileTexts.BackupErase, MobileTexts.BackupEraseMessage, MobileTexts.BackupEraseAccept, Strings.Common_Cancel)
                && _backup.IsSupported)
            {
                await _backup.EraseAsync();
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(MobileTexts.SomethingWrong, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }
        finally
        {
            BackupEraseButton.IsEnabled = true;
            ShowBackup();
        }
    }

    private async void OnBackupResumeClicked(object? sender, EventArgs e)
    {
        BackupResumeButton.IsEnabled = false;
        await _backup.ResumeAsync();
        BackupResumeButton.IsEnabled = true;
        ShowBackup();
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

    private void OnSoundsToggled(object? sender, ToggledEventArgs e)
    {
        if (_settings.Sounds != e.Value)
        {
            _settings.Sounds = e.Value;
        }
    }

    private void OnPlayersTapped(object? sender, TappedEventArgs e) => PlayersSwitch.IsToggled = !PlayersSwitch.IsToggled;

    private async void OnPlayersToggled(object? sender, ToggledEventArgs e)
    {
        if (_players.IsShared == e.Value)
        {
            return;
        }

        try
        {
            await _players.AnswerAsync(e.Value);
            _ = Task.Run(() => _players.RefreshAsync());
        }
        catch (Exception exception)
        {
            PlayersSwitch.IsToggled = _players.IsShared;
            await DisplayAlertAsync(MobileTexts.SomethingWrong, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e) => await Navigation.PopModalAsync();
}

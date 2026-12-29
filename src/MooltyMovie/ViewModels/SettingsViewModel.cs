using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Players;
using MooltyMovie.Services;

namespace MooltyMovie.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly MooltyMovieSettings _settings;
    private readonly MooltyMovieSettingsLocation _location;
    private readonly PlayersService _players;

    public SettingsViewModel(
        MooltyMovieSettings settings,
        MooltyMovieSettingsLocation location,
        PlayersService players)
    {
        _settings = settings;
        _location = location;
        _players = players;

        Language = settings.Language;
        QuickKeyboardChoice = settings.QuickKeyboardChoice;
        Animations = settings.Animations;
        Sounds = settings.Sounds;
        CheckForUpdates = settings.CheckForUpdates;
        SharesScores = players.IsShared;
    }

    public bool HasPlayersRanking => _players.IsAvailable;

    [ObservableProperty]
    public partial bool SharesScores { get; set; }

    public event EventHandler<bool>? CloseRequested;

    public bool HasUpdateSettings { get; } = !StorePackage.IsCurrent;

    [ObservableProperty]
    public partial string Language { get; set; }

    [ObservableProperty]
    public partial bool QuickKeyboardChoice { get; set; }

    [ObservableProperty]
    public partial bool Animations { get; set; }

    [ObservableProperty]
    public partial bool Sounds { get; set; }

    [ObservableProperty]
    public partial bool CheckForUpdates { get; set; }

    [ObservableProperty]
    public partial string ErrorMessage { get; set; } = string.Empty;

    [RelayCommand]
    private async Task SaveAsync()
    {
        var previousLanguage = _settings.Language;
        var previousQuickKeyboardChoice = _settings.QuickKeyboardChoice;
        var previousAnimations = _settings.Animations;
        var previousSounds = _settings.Sounds;
        var previousCheckForUpdates = _settings.CheckForUpdates;

        _settings.Language = Language;
        _settings.QuickKeyboardChoice = QuickKeyboardChoice;
        _settings.Animations = Animations;
        _settings.Sounds = Sounds;
        _settings.CheckForUpdates = CheckForUpdates;

        try
        {
            MooltyMovieSettingsFile.SaveUserSettings(_location.FilePath, _settings);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _settings.Language = previousLanguage;
            _settings.QuickKeyboardChoice = previousQuickKeyboardChoice;
            _settings.Animations = previousAnimations;
            _settings.Sounds = previousSounds;
            _settings.CheckForUpdates = previousCheckForUpdates;
            ErrorMessage = TextFormat.Fill(Strings.Settings_SaveFailed, _location.FilePath, exception.Message);
            return;
        }

        try
        {
            if (SharesScores != _players.IsShared)
            {
                await _players.AnswerAsync(SharesScores);
            }
        }
        catch (Exception exception)
        {
            ErrorMessage = TextFormat.Fill(Strings.Common_Error, exception.Message);
            return;
        }

        CloseRequested?.Invoke(this, true);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);
}

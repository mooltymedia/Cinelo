using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Localization;
using MooltyMovie.Services;

namespace MooltyMovie.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly MooltyMovieSettings _settings;
    private readonly MooltyMovieSettingsLocation _location;

    public SettingsViewModel(
        MooltyMovieSettings settings,
        MooltyMovieSettingsLocation location)
    {
        _settings = settings;
        _location = location;

        Language = settings.Language;
        QuickKeyboardChoice = settings.QuickKeyboardChoice;
        ShowDuelStats = settings.ShowDuelStats;
        Animations = settings.Animations;
        Sounds = settings.Sounds;
        CheckForUpdates = settings.CheckForUpdates;
    }

    public event EventHandler<bool>? CloseRequested;

    public bool HasUpdateSettings { get; } = !StorePackage.IsCurrent;

    [ObservableProperty]
    public partial string Language { get; set; }

    [ObservableProperty]
    public partial bool QuickKeyboardChoice { get; set; }

    [ObservableProperty]
    public partial bool ShowDuelStats { get; set; }

    [ObservableProperty]
    public partial bool Animations { get; set; }

    [ObservableProperty]
    public partial bool Sounds { get; set; }

    [ObservableProperty]
    public partial bool CheckForUpdates { get; set; }

    [ObservableProperty]
    public partial string ErrorMessage { get; set; } = string.Empty;

    [RelayCommand]
    private void Save()
    {
        var previousLanguage = _settings.Language;
        var previousQuickKeyboardChoice = _settings.QuickKeyboardChoice;
        var previousShowDuelStats = _settings.ShowDuelStats;
        var previousAnimations = _settings.Animations;
        var previousSounds = _settings.Sounds;
        var previousCheckForUpdates = _settings.CheckForUpdates;

        _settings.Language = Language;
        _settings.QuickKeyboardChoice = QuickKeyboardChoice;
        _settings.ShowDuelStats = ShowDuelStats;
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
            _settings.ShowDuelStats = previousShowDuelStats;
            _settings.Animations = previousAnimations;
            _settings.Sounds = previousSounds;
            _settings.CheckForUpdates = previousCheckForUpdates;
            ErrorMessage = TextFormat.Fill(Strings.Settings_SaveFailed, _location.FilePath, exception.Message);
            return;
        }

        CloseRequested?.Invoke(this, true);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);
}

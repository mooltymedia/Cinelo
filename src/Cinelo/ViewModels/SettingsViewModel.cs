using System.IO;
using System.Net.Http;
using Cinelo.Core.Configuration;
using Cinelo.Core.Localization;
using Cinelo.Core.Tmdb;
using Cinelo.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly CineloSettings _settings;
    private readonly CineloSettingsLocation _location;
    private readonly ITmdbClient _tmdbClient;
    private readonly IDialogService _dialogService;
    private int _directoryCheck;

    public SettingsViewModel(
        CineloSettings settings,
        CineloSettingsLocation location,
        ITmdbClient tmdbClient,
        IDialogService dialogService)
    {
        _settings = settings;
        _location = location;
        _tmdbClient = tmdbClient;
        _dialogService = dialogService;

        Language = settings.Language;
        MoviesDirectory = settings.MoviesDirectory;
        TmdbApiKey = settings.TmdbApiKey;
        OfficialPosters = settings.OfficialPosters;
        QuickKeyboardChoice = settings.QuickKeyboardChoice;
        ShowDuelStats = settings.ShowDuelStats;
        Animations = settings.Animations;
        Sounds = settings.Sounds;
        CheckForUpdates = settings.CheckForUpdates;
        UpdateMoviesDirectoryStatus();
    }

    public event EventHandler<bool>? CloseRequested;

    public bool HasUpdateSettings { get; } = !StorePackage.IsCurrent;

    [ObservableProperty]
    public partial string Language { get; set; }

    [ObservableProperty]
    public partial string MoviesDirectory { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TestApiKeyCommand))]
    public partial string TmdbApiKey { get; set; }

    [ObservableProperty]
    public partial bool OfficialPosters { get; set; }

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
    public partial string MoviesDirectoryStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool? IsMoviesDirectoryValid { get; set; }

    [ObservableProperty]
    public partial string ApiKeyStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool? IsApiKeyValid { get; set; }

    [ObservableProperty]
    public partial string ErrorMessage { get; set; } = string.Empty;

    partial void OnMoviesDirectoryChanged(string value) => UpdateMoviesDirectoryStatus();

    partial void OnTmdbApiKeyChanged(string value)
    {
        IsApiKeyValid = null;
        ApiKeyStatus = string.Empty;
    }

    [RelayCommand]
    private void BrowseMoviesDirectory()
    {
        var folder = _dialogService.PickFolder(Strings.Settings_PickFolder, MoviesDirectory);
        if (folder is not null)
        {
            MoviesDirectory = folder;
        }
    }

    private bool CanTestApiKey() => !string.IsNullOrWhiteSpace(TmdbApiKey);

    [RelayCommand(CanExecute = nameof(CanTestApiKey))]
    private async Task TestApiKeyAsync(CancellationToken cancellationToken)
    {
        IsApiKeyValid = null;
        ApiKeyStatus = Strings.Settings_Checking;

        try
        {
            IsApiKeyValid = await _tmdbClient.IsApiKeyValidAsync(TmdbApiKey, cancellationToken);
            ApiKeyStatus = IsApiKeyValid == true ? Strings.Settings_KeyValid : Strings.Settings_KeyRefused;
        }
        catch (HttpRequestException exception)
        {
            IsApiKeyValid = false;
            ApiKeyStatus = TextFormat.Fill(Strings.Settings_TmdbUnreachable, exception.Message);
        }
    }

    [RelayCommand]
    private void Save()
    {
        var previousLanguage = _settings.Language;
        var previousMoviesDirectory = _settings.MoviesDirectory;
        var previousApiKey = _settings.TmdbApiKey;
        var previousOfficialPosters = _settings.OfficialPosters;
        var previousQuickKeyboardChoice = _settings.QuickKeyboardChoice;
        var previousShowDuelStats = _settings.ShowDuelStats;
        var previousAnimations = _settings.Animations;
        var previousSounds = _settings.Sounds;
        var previousCheckForUpdates = _settings.CheckForUpdates;

        _settings.Language = Language;
        _settings.MoviesDirectory = MoviesDirectory.Trim();
        _settings.TmdbApiKey = TmdbApiKey.Trim();
        _settings.OfficialPosters = OfficialPosters;
        _settings.QuickKeyboardChoice = QuickKeyboardChoice;
        _settings.ShowDuelStats = ShowDuelStats;
        _settings.Animations = Animations;
        _settings.Sounds = Sounds;
        _settings.CheckForUpdates = CheckForUpdates;

        try
        {
            CineloSettingsFile.SaveUserSettings(_location.FilePath, _settings);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _settings.Language = previousLanguage;
            _settings.MoviesDirectory = previousMoviesDirectory;
            _settings.TmdbApiKey = previousApiKey;
            _settings.OfficialPosters = previousOfficialPosters;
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

    private void UpdateMoviesDirectoryStatus() => _ = CheckMoviesDirectoryAsync(MoviesDirectory);

    private async Task CheckMoviesDirectoryAsync(string directory)
    {
        var check = ++_directoryCheck;
        if (string.IsNullOrWhiteSpace(directory))
        {
            IsMoviesDirectoryValid = null;
            MoviesDirectoryStatus = Strings.Settings_NoFolder;
            return;
        }

        IsMoviesDirectoryValid = null;
        MoviesDirectoryStatus = Strings.Settings_CheckingFolder;
        var exists = await Task.Run(() => Directory.Exists(directory));
        if (check != _directoryCheck)
        {
            return;
        }

        IsMoviesDirectoryValid = exists;
        MoviesDirectoryStatus = exists ? Strings.Settings_FolderFound : Strings.Settings_FolderNotFound;
    }
}

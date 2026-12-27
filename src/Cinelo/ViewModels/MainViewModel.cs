using Cinelo.Core.Catalog;
using Cinelo.Core.Configuration;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Library;
using System.Collections.ObjectModel;
using System.IO;
using Cinelo.Core.Localization;
using Cinelo.Core.Metadata;
using Cinelo.Core.Profiles;
using Cinelo.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class MainViewModel(
    CineloSettings settings,
    CineloSettingsLocation settingsLocation,
    ISoundPlayer soundPlayer,
    ILibrarySynchronizer librarySynchronizer,
    ICatalogSynchronizer catalogSynchronizer,
    IMetadataUpdater metadataUpdater,
    IDialogService dialogService,
    IAppRestarter appRestarter,
    IProfileRepository profileRepository,
    ProfileContext profileContext,
    TimeProvider timeProvider,
    DuelViewModel duel,
    UpdateViewModel update) : ObservableObject
{
    private CancellationToken _lifetimeToken;

    private bool HasMoviesDirectory => !string.IsNullOrWhiteSpace(settings.MoviesDirectory);

    public DuelViewModel Duel { get; } = duel;

    public UpdateViewModel Update { get; } = update;

    public bool SoundsEnabled => settings.Sounds;

    public string SoundsToolTip => settings.Sounds ? Strings.Main_SoundsOff : Strings.Main_SoundsOn;

    public ObservableCollection<ProfileChoiceViewModel> Profiles { get; } = [];

    [ObservableProperty]
    public partial string CurrentProfileName { get; private set; } = Profile.Default.Name;

    [ObservableProperty]
    public partial ProfileKind CurrentProfileKind { get; private set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenSettingsCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial double ProgressValue { get; set; }

    [ObservableProperty]
    public partial double ProgressMaximum { get; set; } = 1;

    [ObservableProperty]
    public partial bool IsProgressIndeterminate { get; set; } = true;

    public async Task InitializeAsync(DatabaseMigrationResult migrationResult, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(migrationResult);

        _lifetimeToken = cancellationToken;
        await NameFirstProfileAsync(migrationResult, cancellationToken);
        await LoadProfilesAsync(null, cancellationToken);
        _ = Update.CheckAsync(cancellationToken);
        var metadataResult = await RefreshLibraryAsync(migrationResult, cancellationToken);

        if (HasMoviesDirectory && metadataResult is { IsTmdbConfigured: false } && !cancellationToken.IsCancellationRequested)
        {
            await OpenSettingsAsync();
        }
    }

    private async Task NameFirstProfileAsync(DatabaseMigrationResult migrationResult, CancellationToken cancellationToken)
    {
        if (!migrationResult.WasCreated || Strings.Profiles_FirstName == Profile.Default.Name)
        {
            return;
        }

        foreach (var profile in await profileRepository.GetAllAsync(cancellationToken))
        {
            await profileRepository.UpdateAsync(profile.Id, Strings.Profiles_FirstName, profile.Kind, profile.Source, timeProvider.GetUtcNow(), cancellationToken);
        }
    }

    [RelayCommand]
    private async Task OpenRankingAsync()
    {
        dialogService.ShowRanking();
        await Duel.ReloadAsync(_lifetimeToken);
    }

    [RelayCommand]
    private void OpenAbout() => dialogService.ShowAbout();

    [RelayCommand]
    private async Task SwitchProfileAsync(ProfileChoiceViewModel? choice)
    {
        if (choice is null || choice.Profile.Id == profileContext.Current.Id)
        {
            return;
        }

        await profileRepository.MarkUsedAsync(choice.Profile.Id, timeProvider.GetUtcNow(), _lifetimeToken);
        await LoadProfilesAsync(choice.Profile.Id, _lifetimeToken);
        await Duel.StartOverAsync(_lifetimeToken);
    }

    [RelayCommand]
    private async Task ManageProfilesAsync()
    {
        var result = dialogService.ShowProfiles();
        if (!result.HasChanges && result.ResetProfileIds.Count == 0)
        {
            return;
        }

        var previousSources = Profiles.Select(choice => (choice.Profile.Id, choice.Profile.Source)).ToHashSet();
        var previous = profileContext.Current;
        await LoadProfilesAsync(result.ImportedProfileId ?? previous.Id, _lifetimeToken);
        var current = profileContext.Current;

        var usesCatalog = await catalogSynchronizer.SynchronizeAsync(_lifetimeToken);

        if (result.ImportedProfileId is not null || result.ResetProfileIds.Contains(current.Id) || current.Id != previous.Id || current.Kind != previous.Kind || current.Source != previous.Source)
        {
            await profileRepository.MarkUsedAsync(current.Id, timeProvider.GetUtcNow(), _lifetimeToken);
            await Duel.StartOverAsync(_lifetimeToken);
        }

        if (usesCatalog && !IsBusy && Profiles.Any(choice => !previousSources.Contains((choice.Profile.Id, choice.Profile.Source))))
        {
            await RefreshLibraryAsync(null, _lifetimeToken);
        }
    }

    private async Task LoadProfilesAsync(long? preferredProfileId, CancellationToken cancellationToken)
    {
        var profiles = await profileRepository.GetAllAsync(cancellationToken);
        var current = profiles.FirstOrDefault(profile => profile.Id == preferredProfileId)
            ?? profiles.OrderByDescending(profile => profile.LastUsedAt).ThenBy(profile => profile.Id).FirstOrDefault()
            ?? Profile.Default;

        profileContext.Set(current);

        Profiles.Clear();
        foreach (var profile in profiles)
        {
            Profiles.Add(new ProfileChoiceViewModel(profile, profile.Id == current.Id));
        }

        CurrentProfileName = current.Name;
        CurrentProfileKind = current.Kind;
    }

    [RelayCommand]
    private void ToggleSounds()
    {
        settings.Sounds = !settings.Sounds;
        NotifySoundsChanged();

        try
        {
            CineloSettingsFile.SaveUserSettings(settingsLocation.FilePath, settings);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusMessage = TextFormat.Fill(Strings.Main_SoundNotSaved, exception.Message);
        }
    }

    private void NotifySoundsChanged()
    {
        OnPropertyChanged(nameof(SoundsEnabled));
        OnPropertyChanged(nameof(SoundsToolTip));
        if (settings.Sounds)
        {
            soundPlayer.Prepare();
        }
        else
        {
            soundPlayer.StopAll();
        }
    }

    private bool CanOpenSettings() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanOpenSettings))]
    private async Task OpenSettingsAsync()
    {
        var hadMoviesDirectory = HasMoviesDirectory;
        var previousLanguage = settings.Language;

        if (dialogService.ShowSettings())
        {
            NotifySoundsChanged();

            if (settings.Language != previousLanguage && dialogService.Confirm(Strings.Settings_ConfirmRestart))
            {
                appRestarter.Restart();
                return;
            }

            if (!hadMoviesDirectory && HasMoviesDirectory)
            {
                await OfferLibraryAsync(_lifetimeToken);
            }

            await Duel.ReloadAsync(_lifetimeToken);
            await RefreshLibraryAsync(null, _lifetimeToken);
        }
    }

    private async Task OfferLibraryAsync(CancellationToken cancellationToken)
    {
        var profile = profileContext.Current;
        if (profile.Source != ProfileSource.Catalog
            || !dialogService.Confirm(TextFormat.Fill(Strings.Main_OfferLibrary, profile.Name)))
        {
            return;
        }

        await profileRepository.UpdateAsync(profile.Id, profile.Name, profile.Kind, ProfileSource.Both, timeProvider.GetUtcNow(), cancellationToken);
        await LoadProfilesAsync(profile.Id, cancellationToken);
    }

    private async Task<MetadataUpdateResult?> RefreshLibraryAsync(
        DatabaseMigrationResult? migrationResult,
        CancellationToken cancellationToken)
    {
        IsBusy = true;
        IsProgressIndeterminate = true;
        StatusMessage = HasMoviesDirectory ? Strings.Status_ReadingFolder : Strings.Status_PreparingMovies;

        try
        {
            var libraryResult = HasMoviesDirectory
                ? await librarySynchronizer.SynchronizeAsync(settings.MoviesDirectory, cancellationToken)
                : null;
            var usesCatalog = await catalogSynchronizer.SynchronizeAsync(cancellationToken);
            var libraryStatus = FormatStatus(migrationResult, libraryResult);
            StatusMessage = libraryStatus;

            if (usesCatalog && !Duel.HasDuel)
            {
                await Duel.ReloadAsync(cancellationToken);
            }

            var progress = new Progress<MetadataProgress>(value =>
            {
                IsProgressIndeterminate = false;
                ProgressMaximum = Math.Max(1, value.Total);
                ProgressValue = value.Processed;
                StatusMessage = Capitalize(string.Join(" · ", new[] { libraryStatus, TextFormat.Fill(Strings.Status_MetadataProgress, value.Processed, value.Total) }.Where(part => part.Length > 0)));
            });

            var metadataResult = await metadataUpdater.UpdateAsync(progress, cancellationToken);
            StatusMessage = AppendMetadataStatus(libraryStatus, metadataResult);

            if (!usesCatalog || !Duel.IsWorking)
            {
                await Duel.ReloadAsync(cancellationToken);
            }

            await RefreshExpiredMetadataAsync(cancellationToken);

            return metadataResult;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            StatusMessage = TextFormat.Fill(Strings.Common_Error, exception.Message);
            return null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RefreshExpiredMetadataAsync(CancellationToken cancellationToken)
    {
        var status = StatusMessage;
        var isRunning = true;
        var progress = new Progress<MetadataProgress>(value =>
        {
            if (!isRunning)
            {
                return;
            }

            IsProgressIndeterminate = false;
            ProgressMaximum = Math.Max(1, value.Total);
            ProgressValue = value.Processed;
            StatusMessage = TextFormat.Fill(Strings.Status_RefreshProgress, value.Processed, value.Total);
        });

        try
        {
            var refreshedCount = await metadataUpdater.RefreshExpiredAsync(progress, cancellationToken);
            isRunning = false;
            if (refreshedCount > 0 && !Duel.IsWorking)
            {
                await Duel.ReloadAsync(cancellationToken);
            }

            StatusMessage = refreshedCount == 0
                ? status
                : Capitalize(string.Join(" · ", new[] { status, TextFormat.Count(refreshedCount, Strings.Status_Refreshed_One, Strings.Status_Refreshed_Other) }.Where(part => part.Length > 0)));
        }
        finally
        {
            isRunning = false;
        }
    }

    private string AppendMetadataStatus(string libraryStatus, MetadataUpdateResult result)
    {
        var parts = new List<string>();

        if (!result.IsTmdbConfigured && HasMoviesDirectory)
        {
            parts.Add(Strings.Status_MissingKey);
        }

        if (result.MetadataUpdatedCount > 0)
        {
            parts.Add(TextFormat.Count(result.MetadataUpdatedCount, Strings.Status_Metadata_One, Strings.Status_Metadata_Other));
        }

        if (result.PostersSavedCount > 0)
        {
            parts.Add(TextFormat.Count(result.PostersSavedCount, Strings.Status_Posters_One, Strings.Status_Posters_Other));
        }

        if (result.NotFoundCount > 0)
        {
            parts.Add(TextFormat.Count(result.NotFoundCount, Strings.Status_NotFound_One, Strings.Status_NotFound_Other));
        }

        if (result.FailedCount > 0)
        {
            parts.Add(TextFormat.Count(result.FailedCount, Strings.Status_Failed_One, Strings.Status_Failed_Other));
        }

        if (result.WithoutPosterCount > 0)
        {
            parts.Add(TextFormat.Count(result.WithoutPosterCount, Strings.Status_WithoutPoster_One, Strings.Status_WithoutPoster_Other));
        }

        return Capitalize(string.Join(" · ", parts));
    }

    private string FormatStatus(DatabaseMigrationResult? migrationResult, LibrarySynchronizationResult? result)
    {
        var parts = new List<string>();

        if (migrationResult is { WasUpgraded: true })
        {
            parts.Add(TextFormat.Fill(Strings.Status_DatabaseUpgraded, migrationResult.CurrentVersion));
        }

        if (result is null)
        {
            return Capitalize(string.Join(" · ", parts));
        }

        if (!result.IsDirectoryAvailable)
        {
            parts.Add(TextFormat.Fill(Strings.Status_FolderUnavailable, settings.MoviesDirectory, TextFormat.Count(result.PresentCount, Strings.Status_KnownMovies_One, Strings.Status_KnownMovies_Other)));
            return Capitalize(string.Join(" · ", parts));
        }

        if (result.AddedCount > 0)
        {
            parts.Add(TextFormat.Count(result.AddedCount, Strings.Status_Added_One, Strings.Status_Added_Other));
        }

        if (result.ReturnedCount > 0)
        {
            parts.Add(TextFormat.Count(result.ReturnedCount, Strings.Status_Returned_One, Strings.Status_Returned_Other));
        }

        if (result.UpdatedCount > 0)
        {
            parts.Add(TextFormat.Count(result.UpdatedCount, Strings.Status_Renamed_One, Strings.Status_Renamed_Other));
        }

        if (result.MissingCount > 0)
        {
            parts.Add(TextFormat.Count(result.MissingCount, Strings.Status_Missing_One, Strings.Status_Missing_Other));
        }

        if (result.IgnoredDuplicateFiles.Count > 0)
        {
            parts.Add(TextFormat.Count(result.IgnoredDuplicateFiles.Count, Strings.Status_Duplicates_One, Strings.Status_Duplicates_Other));
        }

        return Capitalize(string.Join(" · ", parts));
    }

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}

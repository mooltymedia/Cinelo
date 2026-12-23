using Cinelo.Core.Catalog;
using Cinelo.Core.Configuration;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Library;
using System.Collections.ObjectModel;
using System.IO;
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
    IProfileRepository profileRepository,
    ProfileContext profileContext,
    TimeProvider timeProvider,
    DuelViewModel duel) : ObservableObject
{
    private CancellationToken _lifetimeToken;

    private bool HasMoviesDirectory => !string.IsNullOrWhiteSpace(settings.MoviesDirectory);

    public DuelViewModel Duel { get; } = duel;

    public bool SoundsEnabled => settings.Sounds;

    public string SoundsToolTip => settings.Sounds ? "Couper les sons (M)" : "Remettre les sons (M)";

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
        await LoadProfilesAsync(null, cancellationToken);
        var metadataResult = await RefreshLibraryAsync(migrationResult, cancellationToken);

        if (HasMoviesDirectory && metadataResult is { IsTmdbConfigured: false } && !cancellationToken.IsCancellationRequested)
        {
            await OpenSettingsAsync();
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
        if (!dialogService.ShowProfiles())
        {
            return;
        }

        var previousSources = Profiles.Select(choice => (choice.Profile.Id, choice.Profile.Source)).ToHashSet();
        var previous = profileContext.Current;
        await LoadProfilesAsync(previous.Id, _lifetimeToken);
        var current = profileContext.Current;

        var usesCatalog = await catalogSynchronizer.SynchronizeAsync(_lifetimeToken);

        if (current.Id != previous.Id || current.Kind != previous.Kind || current.Source != previous.Source)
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
            StatusMessage = $"Réglage du son non enregistré : {exception.Message}";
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

        if (dialogService.ShowSettings())
        {
            NotifySoundsChanged();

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
            || !dialogService.Confirm($"Ajouter les films de ce dossier au profil \"{profile.Name}\", en plus des films connus ?"))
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
        StatusMessage = HasMoviesDirectory ? "Lecture du dossier des films..." : "Préparation des films...";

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
                StatusMessage = Capitalize(string.Join(" · ", new[] { libraryStatus, $"infos et affiches : {value.Processed} / {value.Total}" }.Where(part => part.Length > 0)));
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
            StatusMessage = $"Erreur : {exception.Message}";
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
            StatusMessage = $"Mise à jour des infos TMDb : {value.Processed} / {value.Total}";
        });

        try
        {
            var refreshedCount = await metadataUpdater.RefreshExpiredAsync(progress, cancellationToken);
            isRunning = false;
            StatusMessage = refreshedCount == 0
                ? status
                : Capitalize(string.Join(" · ", new[] { status, Pluralize(refreshedCount, "fiche TMDb mise à jour", "fiches TMDb mises à jour") }.Where(part => part.Length > 0)));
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
            parts.Add("clé TMDb manquante");
        }

        if (result.MetadataUpdatedCount > 0)
        {
            parts.Add(Pluralize(result.MetadataUpdatedCount, "fiche TMDb", "fiches TMDb"));
        }

        if (result.PostersSavedCount > 0)
        {
            parts.Add(Pluralize(result.PostersSavedCount, "affiche enregistrée", "affiches enregistrées"));
        }

        if (result.NotFoundCount > 0)
        {
            parts.Add(Pluralize(result.NotFoundCount, "film introuvable sur TMDb", "films introuvables sur TMDb"));
        }

        if (result.FailedCount > 0)
        {
            parts.Add(Pluralize(result.FailedCount, "échec (nouvel essai au prochain lancement)", "échecs (nouvel essai au prochain lancement)"));
        }

        if (result.WithoutPosterCount > 0)
        {
            parts.Add(Pluralize(result.WithoutPosterCount, "film sans affiche", "films sans affiche"));
        }

        return Capitalize(string.Join(" · ", parts));
    }

    private string FormatStatus(DatabaseMigrationResult? migrationResult, LibrarySynchronizationResult? result)
    {
        var parts = new List<string>();

        if (migrationResult is { WasUpgraded: true })
        {
            parts.Add($"base mise à jour en version {migrationResult.CurrentVersion}");
        }

        if (result is null)
        {
            return Capitalize(string.Join(" · ", parts));
        }

        if (!result.IsDirectoryAvailable)
        {
            parts.Add($"dossier {settings.MoviesDirectory} inaccessible, {Pluralize(result.PresentCount, "film connu", "films connus")}");
            return Capitalize(string.Join(" · ", parts));
        }

        if (result.AddedCount > 0)
        {
            parts.Add(Pluralize(result.AddedCount, "nouveau film", "nouveaux films"));
        }

        if (result.ReturnedCount > 0)
        {
            parts.Add(Pluralize(result.ReturnedCount, "film revenu", "films revenus"));
        }

        if (result.UpdatedCount > 0)
        {
            parts.Add(Pluralize(result.UpdatedCount, "film renommé", "films renommés"));
        }

        if (result.MissingCount > 0)
        {
            parts.Add(Pluralize(result.MissingCount, "film disparu", "films disparus"));
        }

        if (result.IgnoredDuplicateFiles.Count > 0)
        {
            parts.Add(Pluralize(result.IgnoredDuplicateFiles.Count, "doublon ignoré", "doublons ignorés"));
        }

        return Capitalize(string.Join(" · ", parts));
    }

    private static string Pluralize(int count, string singular, string plural) =>
        $"{count} {(count > 1 ? plural : singular)}";

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}

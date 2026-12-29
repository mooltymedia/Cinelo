using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Data.Migrations;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Players;
using MooltyMovie.Core.Profiles;
using MooltyMovie.Core.Sync;
using MooltyMovie.Services;

namespace MooltyMovie.ViewModels;

public partial class MainViewModel(
    MooltyMovieSettings settings,
    MooltyMovieSettingsLocation settingsLocation,
    ISoundPlayer soundPlayer,
    ICatalogSynchronizer catalogSynchronizer,
    IDialogService dialogService,
    IAppRestarter appRestarter,
    IProfileRepository profileRepository,
    ProfileContext profileContext,
    TimeProvider timeProvider,
    SyncService sync,
    SyncRunner syncRunner,
    PlayersService players,
    DuelViewModel duel,
    UpdateViewModel update) : ObservableObject
{
    private readonly HashSet<long> _remotelyChangedProfileIds = [];
    private CancellationToken _lifetimeToken;
    private bool _isApplyingRemoteChanges;

    public DuelViewModel Duel { get; } = duel;

    public UpdateViewModel Update { get; } = update;

    public bool SoundsEnabled => settings.Sounds;

    public string SoundsToolTip => settings.Sounds ? Strings.Main_SoundsOff : Strings.Main_SoundsOn;

    public ObservableCollection<ProfileChoiceViewModel> Profiles { get; } = [];

    [ObservableProperty]
    public partial string CurrentProfileName { get; private set; } = Profile.Default.Name;

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenSettingsCommand))]
    public partial bool IsBusy { get; set; }

    public async Task InitializeAsync(DatabaseMigrationResult migrationResult, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(migrationResult);

        _lifetimeToken = cancellationToken;
        await NameFirstProfileAsync(migrationResult, cancellationToken);
        await LoadProfilesAsync(null, cancellationToken);
        var context = SynchronizationContext.Current;
        sync.RemoteChangesApplied += (_, changes) => context?.Post(_ => ReceiveRemoteChanges(changes.ProfileIds), null);
        _ = Update.CheckAsync(cancellationToken);
        await PrepareMoviesAsync(migrationResult, cancellationToken);
        syncRunner.Start();
    }

    private async Task NameFirstProfileAsync(DatabaseMigrationResult migrationResult, CancellationToken cancellationToken)
    {
        if (!migrationResult.WasCreated)
        {
            return;
        }

        foreach (var profile in await profileRepository.GetAllAsync(cancellationToken))
        {
            await profileRepository.UpdateAsync(
                profile.Id, Strings.Profiles_FirstName, MovieSelections.ForLanguage(TextFormat.Language), timeProvider.GetUtcNow(), cancellationToken);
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
        if (!result.HasChanges && result.ChangedRankingIds.Count == 0)
        {
            return;
        }

        await RefreshProfilesAsync(
            profileContext.Current.Id,
            current => result.ChangedRankingIds.Contains(current.Id));
    }

    private void ReceiveRemoteChanges(IReadOnlyList<long> profileIds)
    {
        _remotelyChangedProfileIds.UnionWith(profileIds);
        if (!_isApplyingRemoteChanges)
        {
            _ = ApplyRemoteChangesAsync();
        }
    }

    private async Task ApplyRemoteChangesAsync()
    {
        _isApplyingRemoteChanges = true;

        try
        {
            while (_remotelyChangedProfileIds.Count > 0)
            {
                while (Duel.IsWorking)
                {
                    await Task.Delay(100, _lifetimeToken);
                }

                var profileIds = _remotelyChangedProfileIds.ToHashSet();
                _remotelyChangedProfileIds.Clear();

                var hasStartedOver = await RefreshProfilesAsync(profileContext.Current.Id, _ => false);
                if (!hasStartedOver && profileIds.Contains(profileContext.Current.Id))
                {
                    await Duel.ReloadAfterRemoteChangesAsync(_lifetimeToken);
                }

                await dialogService.RefreshOpenWindowsAsync();
            }
        }
        catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            StatusMessage = TextFormat.Fill(Strings.Common_Error, exception.Message);
        }
        finally
        {
            _isApplyingRemoteChanges = false;
        }
    }

    private async Task<bool> RefreshProfilesAsync(long preferredProfileId, Func<Profile, bool> mustStartOver)
    {
        var previous = profileContext.Current;
        await LoadProfilesAsync(preferredProfileId, _lifetimeToken);
        var current = profileContext.Current;

        var startsOver = mustStartOver(current) || current.Id != previous.Id || current.MovieSelection != previous.MovieSelection;
        if (startsOver)
        {
            await profileRepository.MarkUsedAsync(current.Id, timeProvider.GetUtcNow(), _lifetimeToken);
            await Duel.StartOverAsync(_lifetimeToken);
        }

        return startsOver;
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
    }

    [RelayCommand]
    private void ToggleSounds()
    {
        settings.Sounds = !settings.Sounds;
        NotifySoundsChanged();

        try
        {
            MooltyMovieSettingsFile.SaveUserSettings(settingsLocation.FilePath, settings);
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
        var previousLanguage = settings.Language;

        if (dialogService.ShowSettings())
        {
            NotifySoundsChanged();
            _ = Task.Run(() => players.RefreshAsync(_lifetimeToken), _lifetimeToken);

            if (settings.Language != previousLanguage && dialogService.Confirm(Strings.Settings_ConfirmRestart))
            {
                appRestarter.Restart();
                return;
            }

            await Duel.ReloadAsync(_lifetimeToken);
        }
    }

    private async Task PrepareMoviesAsync(DatabaseMigrationResult migrationResult, CancellationToken cancellationToken)
    {
        IsBusy = true;
        StatusMessage = Strings.Status_PreparingMovies;

        try
        {
            await catalogSynchronizer.SynchronizeAsync(cancellationToken);
            await Duel.ReloadAsync(cancellationToken);
            StatusMessage = migrationResult.WasUpgraded
                ? TextFormat.Fill(Strings.Status_DatabaseUpgraded, migrationResult.CurrentVersion)
                : string.Empty;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            StatusMessage = TextFormat.Fill(Strings.Common_Error, exception.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }
}

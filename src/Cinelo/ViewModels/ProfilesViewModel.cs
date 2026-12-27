using System.Collections.ObjectModel;
using System.IO;
using Cinelo.Core.Configuration;
using Cinelo.Core.Exchange;
using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;
using Cinelo.Core.Sync;
using Cinelo.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class ProfilesViewModel(
    IProfileRepository profileRepository,
    IProfileExchange profileExchange,
    IDialogService dialogService,
    DeviceLinkViewModel devices,
    CineloSettings settings,
    TimeProvider timeProvider) : ObservableObject
{
    private readonly List<ProfileEditViewModel> _deleted = [];
    private readonly HashSet<long> _reset = [];

    public event EventHandler<bool>? CloseRequested;

    public ObservableCollection<ProfileEditViewModel> Profiles { get; } = [];

    public DeviceLinkViewModel Devices { get; } = devices;

    public Task RefreshAsync() => HasPendingChanges || LoadCommand.IsRunning ? Task.CompletedTask : LoadCommand.ExecuteAsync(null);

    public long? ImportedProfileId { get; private set; }

    public IReadOnlySet<long> ResetProfileIds => _reset;

    [ObservableProperty]
    public partial string StatusMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Profiles.Clear();
        _deleted.Clear();

        foreach (var profile in await profileRepository.GetAllAsync(cancellationToken))
        {
            Profiles.Add(new ProfileEditViewModel(profile.Id, profile.Name, profile.Kind, profile.Source, profile.DuelCount));
        }

        DeleteCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void Add()
    {
        var number = Profiles.Count + 1;
        var name = TextFormat.Fill(Strings.Profiles_DefaultName, number);
        while (Profiles.Any(profile => string.Equals(profile.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            name = TextFormat.Fill(Strings.Profiles_DefaultName, ++number);
        }

        var source = string.IsNullOrWhiteSpace(settings.MoviesDirectory) ? ProfileSource.Catalog : ProfileSource.Library;
        Profiles.Add(new ProfileEditViewModel(0, name, ProfileKind.General, source));
        DeleteCommand.NotifyCanExecuteChanged();
    }

    private bool CanDelete(ProfileEditViewModel? profile) => profile is not null && Profiles.Count > 1;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete(ProfileEditViewModel? profile)
    {
        if (profile is null || Profiles.Count <= 1)
        {
            return;
        }

        Profiles.Remove(profile);
        if (!profile.IsNew)
        {
            _deleted.Add(profile);
        }

        DeleteCommand.NotifyCanExecuteChanged();
    }

    private bool HasPendingChanges => _deleted.Count > 0 || Profiles.Any(profile => profile.IsNew || profile.HasChanges);

    [RelayCommand]
    private Task ExportAsync(ProfileEditViewModel? profile, CancellationToken cancellationToken) => TransferAsync(async () =>
    {
        if (profile is null || dialogService.PickProfileDestination(profileExchange.GetFileName(profile.OriginalName)) is not { } path)
        {
            return;
        }

        var temporaryPath = path + ".tmp";
        try
        {
            await using (var stream = File.Create(temporaryPath))
            {
                await profileExchange.ExportAsync(profile.Id, stream, cancellationToken);
            }

            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }

        StatusMessage = TextFormat.Fill(Strings.Exchange_Exported, profile.OriginalName);
    });

    [RelayCommand]
    private Task ImportAsync(CancellationToken cancellationToken) => TransferAsync(async () =>
    {
        if (dialogService.PickProfileFile() is not { } path)
        {
            return;
        }

        ProfileFile file;
        await using (var stream = File.OpenRead(path))
        {
            file = await profileExchange.ReadAsync(stream, cancellationToken);
        }

        if (await profileExchange.FindExistingAsync(file, cancellationToken) is { } existing
            && !dialogService.Confirm(TextFormat.Fill(
                Strings.Exchange_ConfirmReplace,
                existing.Name,
                TextFormat.Count(existing.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other),
                TextFormat.Count(file.DecidedDuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other))))
        {
            return;
        }

        ImportedProfileId = await profileExchange.ImportAsync(file, cancellationToken: cancellationToken);
        CloseRequested?.Invoke(this, true);
    });

    [RelayCommand]
    private Task LinkDeviceAsync() => TransferAsync(() =>
    {
        dialogService.ShowDeviceLink();
        return Task.CompletedTask;
    });

    private static bool CanReset(ProfileEditViewModel? profile) => profile is { IsNew: false, DuelCount: > 0 };

    [RelayCommand(CanExecute = nameof(CanReset))]
    private Task ResetAsync(ProfileEditViewModel? profile, CancellationToken cancellationToken) => TransferAsync(async () =>
    {
        if (profile is null
            || !dialogService.Confirm(TextFormat.Fill(
                Strings.Profiles_ConfirmReset,
                profile.OriginalName,
                TextFormat.Count(profile.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other))))
        {
            return;
        }

        await profileExchange.SaveBackupAsync(profile.Id, profile.OriginalName, cancellationToken);
        await profileRepository.ResetRankingAsync(profile.Id, timeProvider.GetUtcNow(), cancellationToken);
        _reset.Add(profile.Id);
        await LoadAsync(cancellationToken);
        StatusMessage = TextFormat.Fill(Strings.Profiles_ResetDone, profile.OriginalName);
    });

    private async Task TransferAsync(Func<Task> transfer)
    {
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;

        if (HasPendingChanges)
        {
            ErrorMessage = Strings.Exchange_PendingChanges;
            return;
        }

        try
        {
            await transfer();
        }
        catch (ProfileFileException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = TextFormat.Fill(Strings.Common_Error, exception.Message);
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        ErrorMessage = string.Empty;

        if (Profiles.Any(profile => string.IsNullOrWhiteSpace(profile.Name)))
        {
            ErrorMessage = Strings.Profiles_NameRequired;
            return;
        }

        var duplicate = Profiles
            .GroupBy(profile => profile.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            ErrorMessage = TextFormat.Fill(Strings.Profiles_DuplicateName, duplicate.Key);
            return;
        }

        foreach (var profile in Profiles.Where(profile => profile.BecomesChildWithRanking))
        {
            var message = TextFormat.Fill(Strings.Profiles_ConfirmChild, profile.OriginalName, TextFormat.Count(profile.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other));

            if (!dialogService.Confirm(message))
            {
                return;
            }
        }

        foreach (var profile in Profiles.Where(profile => profile.HidesRankedMovies))
        {
            var label = profile.Source == ProfileSource.Library ? Strings.Source_Library : Strings.Source_Catalog;
            var message = TextFormat.Fill(Strings.Profiles_ConfirmSource, profile.OriginalName, TextFormat.Count(profile.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other), label);

            if (!dialogService.Confirm(message))
            {
                return;
            }
        }

        if (_deleted.Count > 0)
        {
            var names = string.Join(", ", _deleted.Select(profile => $"\"{profile.OriginalName}\" ({TextFormat.Count(profile.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other)})"));
            var message = _deleted.Count == 1
                ? TextFormat.Fill(Strings.Profiles_ConfirmDelete_One, names)
                : TextFormat.Fill(Strings.Profiles_ConfirmDelete_Other, names);

            if (!dialogService.Confirm(message))
            {
                return;
            }
        }

        try
        {
            var now = timeProvider.GetUtcNow();

            foreach (var profile in _deleted)
            {
                await profileRepository.DeleteAsync(profile.Id, cancellationToken);
            }

            foreach (var profile in Profiles.Where(profile => !profile.IsNew && profile.HasChanges))
            {
                await profileRepository.UpdateAsync(profile.Id, profile.Name, profile.Kind, profile.Source, now, cancellationToken);
            }

            foreach (var profile in Profiles.Where(profile => profile.IsNew))
            {
                await profileRepository.AddAsync(profile.Name, profile.Kind, profile.Source, now, cancellationToken);
            }

            CloseRequested?.Invoke(this, true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = TextFormat.Fill(Strings.Common_Error, exception.Message);
        }
    }
}

using System.Collections.ObjectModel;
using Cinelo.Core.Configuration;
using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;
using Cinelo.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class ProfilesViewModel(
    IProfileRepository profileRepository,
    IDialogService dialogService,
    CineloSettings settings,
    TimeProvider timeProvider) : ObservableObject
{
    private readonly List<ProfileEditViewModel> _deleted = [];

    public event EventHandler<bool>? CloseRequested;

    public ObservableCollection<ProfileEditViewModel> Profiles { get; } = [];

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

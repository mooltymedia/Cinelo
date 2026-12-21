using System.Collections.ObjectModel;
using Cinelo.Core.Profiles;
using Cinelo.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class ProfilesViewModel(
    IProfileRepository profileRepository,
    IDialogService dialogService,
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
            Profiles.Add(new ProfileEditViewModel(profile.Id, profile.Name, profile.IsChild, profile.DuelCount));
        }

        DeleteCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void Add()
    {
        var number = Profiles.Count + 1;
        var name = $"Enfant {number}";
        while (Profiles.Any(profile => string.Equals(profile.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            name = $"Enfant {++number}";
        }

        Profiles.Add(new ProfileEditViewModel(0, name, isChild: true));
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
            ErrorMessage = "Chaque profil doit avoir un nom.";
            return;
        }

        var duplicate = Profiles
            .GroupBy(profile => profile.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            ErrorMessage = $"Deux profils s'appellent \"{duplicate.Key}\".";
            return;
        }

        foreach (var profile in Profiles.Where(profile => profile.BecomesChildWithRanking))
        {
            var message =
                $"Le profil \"{profile.OriginalName}\" a déjà {FrenchFormat.Count(profile.DuelCount, "duel", "duels")}. "
                + "En le passant en Enfant, son classement ne montrera plus que les films d'animation et familiaux, "
                + "et les duels joués ensuite s'ajouteront à ce classement."
                + Environment.NewLine + Environment.NewLine
                + "Pour un enfant, utilise plutôt \"Ajouter un profil\". Passer quand même ce profil en Enfant ?";

            if (!dialogService.Confirm(message))
            {
                return;
            }
        }

        if (_deleted.Count > 0)
        {
            var names = string.Join(", ", _deleted.Select(profile => $"\"{profile.OriginalName}\" ({FrenchFormat.Count(profile.DuelCount, "duel", "duels")})"));
            var message = _deleted.Count == 1
                ? $"Le profil {names} va être supprimé avec ses duels et son classement. Ce n'est pas réversible. Continuer ?"
                : $"Les profils {names} vont être supprimés avec leurs duels et leurs classements. Ce n'est pas réversible. Continuer ?";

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
                await profileRepository.UpdateAsync(profile.Id, profile.Name, profile.IsChild, now, cancellationToken);
            }

            foreach (var profile in Profiles.Where(profile => profile.IsNew))
            {
                await profileRepository.AddAsync(profile.Name, profile.IsChild, now, cancellationToken);
            }

            CloseRequested?.Invoke(this, true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = $"Erreur : {exception.Message}";
        }
    }
}

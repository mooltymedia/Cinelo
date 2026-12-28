using Cinelo.Core.Catalog;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;
using Cinelo.Services;
using Cinelo.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cinelo.Mobile;

public sealed partial class ProfileSwitcher(
    IProfileRepository repository,
    ProfileContext context,
    DuelViewModel duel,
    ICatalogSynchronizer catalogSynchronizer,
    PosterUpdater posters,
    TimeProvider timeProvider) : ObservableObject
{
    [ObservableProperty]
    public partial IReadOnlyList<Profile> Profiles { get; private set; } = [];

    [ObservableProperty]
    public partial Profile Current { get; private set; } = Profile.Default;

    public async Task InitializeAsync(DatabaseMigrationResult migration)
    {
        ArgumentNullException.ThrowIfNull(migration);

        if (migration.WasCreated && Strings.Profiles_FirstName != Profile.Default.Name)
        {
            foreach (var profile in await repository.GetAllAsync())
            {
                await repository.UpdateAsync(profile.Id, Strings.Profiles_FirstName, profile.Kind, profile.Source, timeProvider.GetUtcNow());
            }
        }

        await RefreshAsync();
    }

    public async Task RefreshAsync(long? preferredId = null)
    {
        var profiles = await repository.GetAllAsync();
        var current = profiles.FirstOrDefault(profile => profile.Id == preferredId)
            ?? profiles.OrderByDescending(profile => profile.LastUsedAt).ThenBy(profile => profile.Id).First();
        context.Set(current);
        Profiles = profiles;
        Current = current;
    }

    public async Task<bool> RefreshAfterRemoteChangesAsync()
    {
        var previous = Current;
        await Task.Run(() => catalogSynchronizer.SynchronizeAsync());
        await RefreshAsync(previous.Id);
        if (Current.Id == previous.Id && Current.Kind == previous.Kind && Current.Source == previous.Source)
        {
            return false;
        }

        await repository.MarkUsedAsync(Current.Id, timeProvider.GetUtcNow());
        await duel.StartOverAsync();
        return true;
    }

    public async Task SwitchAsync(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (profile.Id == Current.Id)
        {
            return;
        }

        await repository.MarkUsedAsync(profile.Id, timeProvider.GetUtcNow());
        await RefreshAsync(profile.Id);
        await duel.StartOverAsync();
    }

    public async Task ReloadAsync()
    {
        await RefreshAsync();
        await duel.StartOverAsync();
        posters.Start();
    }

    public string? FindError(Profile? edited, string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            return Strings.Profiles_NameRequired;
        }

        return Profiles.Any(profile => profile.Id != edited?.Id && string.Equals(profile.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            ? TextFormat.Fill(Strings.Profiles_DuplicateName, trimmed)
            : null;
    }

    public async Task AddAsync(string name, ProfileKind kind)
    {
        await repository.AddAsync(name, kind, ProfileSource.Catalog, timeProvider.GetUtcNow());
        await Task.Run(() => catalogSynchronizer.SynchronizeAsync());
        await RefreshAsync(Current.Id);
        posters.Start();
    }

    public async Task UpdateAsync(Profile profile, string name, ProfileKind kind)
    {
        ArgumentNullException.ThrowIfNull(profile);

        await repository.UpdateAsync(profile.Id, name, kind, profile.Source, timeProvider.GetUtcNow());
        await RefreshAsync(Current.Id);
        if (profile.Id == Current.Id && profile.Kind != kind)
        {
            await duel.StartOverAsync();
        }
    }

    public async Task ResetAsync(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        await repository.ResetRankingAsync(profile.Id, timeProvider.GetUtcNow());
        await RefreshAsync(Current.Id);
        if (profile.Id == Current.Id)
        {
            await duel.StartOverAsync();
        }
    }

    public async Task<int> CountErasedDuelsAsync(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return (await repository.CountErasedDuelsAsync(timeProvider.GetUtcNow())).GetValueOrDefault(profile.Id);
    }

    public async Task UndoResetAsync(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        await Task.Run(() => repository.UndoResetAsync(profile.Id, timeProvider.GetUtcNow()));
        await RefreshAsync(Current.Id);
        if (profile.Id == Current.Id)
        {
            await duel.StartOverAsync();
        }
    }

    public async Task DeleteAsync(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (Profiles.Count < 2)
        {
            return;
        }

        var previousId = Current.Id;
        await repository.DeleteAsync(profile.Id);
        await RefreshAsync(previousId);
        if (Current.Id != previousId)
        {
            await repository.MarkUsedAsync(Current.Id, timeProvider.GetUtcNow());
            await duel.StartOverAsync();
        }
    }
}

using Cinelo.Core.Catalog;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Profiles;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public sealed class AppStartup(
    IDatabaseMigrator migrator,
    IProfileRepository profileRepository,
    ProfileContext profileContext,
    ICatalogSynchronizer catalogSynchronizer,
    DuelViewModel duel)
{
    private bool _isStarted;

    public async Task RunAsync()
    {
        if (_isStarted)
        {
            return;
        }

        _isStarted = true;
        await Task.Run(async () =>
        {
            await migrator.MigrateAsync();
            profileContext.Set((await profileRepository.GetAllAsync())[0]);
            await catalogSynchronizer.SynchronizeAsync();
        });
        await duel.LoadNextAsync();
    }
}

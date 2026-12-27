using Cinelo.Core.Catalog;
using Cinelo.Core.Data.Migrations;
using Cinelo.Services;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public sealed class AppStartup(
    IDatabaseMigrator migrator,
    ProfileSwitcher profiles,
    ICatalogSynchronizer catalogSynchronizer,
    MobileSettings settings,
    MobileSync sync,
    DuelViewModel duel)
{
    private DatabaseMigrationResult? _migration;
    private bool _isStarted;

    public async Task RunAsync()
    {
        if (_isStarted)
        {
            return;
        }

        await Task.Run(async () =>
        {
            _migration ??= await migrator.MigrateAsync();
            await catalogSynchronizer.SynchronizeAsync();
        });
        await settings.LoadTmdbKeyAsync();
        await profiles.InitializeAsync(_migration!);
        _isStarted = true;
        await duel.LoadNextAsync();
        await sync.StartAsync();
    }
}

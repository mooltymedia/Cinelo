using Cinelo.Core.Catalog;
using Cinelo.Core.Data.Migrations;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public sealed class AppStartup(
    IDatabaseMigrator migrator,
    ProfileSwitcher profiles,
    ICatalogSynchronizer catalogSynchronizer,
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

        _isStarted = true;
        await Task.Run(async () =>
        {
            _migration = await migrator.MigrateAsync();
            await catalogSynchronizer.SynchronizeAsync();
        });
        await profiles.InitializeAsync(_migration!);
        await duel.LoadNextAsync();
    }
}

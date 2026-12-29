using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Data.Migrations;
using MooltyMovie.Services;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Mobile;

public sealed class AppStartup(
    IDatabaseMigrator migrator,
    ProfileSwitcher profiles,
    ICatalogSynchronizer catalogSynchronizer,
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
        await profiles.InitializeAsync(_migration!);
        _isStarted = true;
        await duel.LoadNextAsync();
        await sync.StartAsync();
    }
}

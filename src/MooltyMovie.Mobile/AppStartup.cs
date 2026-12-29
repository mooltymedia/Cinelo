using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Data.Migrations;
using MooltyMovie.Core.Players;
using MooltyMovie.Services;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Mobile;

public sealed class AppStartup(
    IDatabaseMigrator migrator,
    ProfileSwitcher profiles,
    ICatalogSynchronizer catalogSynchronizer,
    MobileSync sync,
    PlayersService players,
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
            await players.InitializeAsync();
        });
        await profiles.InitializeAsync(_migration!);
        _isStarted = true;
        await duel.LoadNextAsync();
        await sync.StartAsync();
        _ = Task.Run(() => players.RunAsync(CancellationToken.None));
    }
}

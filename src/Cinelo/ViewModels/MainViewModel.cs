using Cinelo.Core.Configuration;
using Cinelo.Core.Data.Migrations;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cinelo.ViewModels;

public partial class MainViewModel(CineloPaths paths) : ObservableObject
{
    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    public void ShowDatabaseStatus(DatabaseMigrationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var state = result switch
        {
            { WasCreated: true } => "créée",
            { WasUpgraded: true } => $"mise à jour de la version {result.PreviousVersion} à la version {result.CurrentVersion}",
            _ => "prête",
        };

        StatusMessage = $"Base {state} (version {result.CurrentVersion}) : {paths.DatabasePath}";
    }
}

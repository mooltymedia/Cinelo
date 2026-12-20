using Cinelo.Core.Configuration;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Library;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cinelo.ViewModels;

public partial class MainViewModel(CineloSettings settings, ILibrarySynchronizer librarySynchronizer) : ObservableObject
{
    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    public async Task InitializeAsync(DatabaseMigrationResult migrationResult)
    {
        ArgumentNullException.ThrowIfNull(migrationResult);

        IsBusy = true;
        StatusMessage = "Lecture du dossier des films...";

        try
        {
            var result = await librarySynchronizer.SynchronizeAsync(settings.MoviesDirectory);
            StatusMessage = FormatStatus(migrationResult, result);
        }
        catch (Exception exception)
        {
            StatusMessage = $"Erreur pendant la lecture du dossier des films : {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string FormatStatus(DatabaseMigrationResult migrationResult, LibrarySynchronizationResult result)
    {
        var parts = new List<string>();

        if (migrationResult.WasUpgraded)
        {
            parts.Add($"base mise à jour en version {migrationResult.CurrentVersion}");
        }

        if (!result.IsDirectoryAvailable)
        {
            parts.Add($"dossier {settings.MoviesDirectory} inaccessible, {Pluralize(result.PresentCount, "film connu", "films connus")}");
            return Capitalize(string.Join(" · ", parts));
        }

        parts.Add(Pluralize(result.PresentCount, "film", "films"));

        if (result.AddedCount > 0)
        {
            parts.Add(Pluralize(result.AddedCount, "nouveau", "nouveaux"));
        }

        if (result.ReturnedCount > 0)
        {
            parts.Add(Pluralize(result.ReturnedCount, "revenu", "revenus"));
        }

        if (result.UpdatedCount > 0)
        {
            parts.Add(Pluralize(result.UpdatedCount, "renommé", "renommés"));
        }

        if (result.MissingCount > 0)
        {
            parts.Add(Pluralize(result.MissingCount, "disparu", "disparus"));
        }

        if (result.IgnoredDuplicateFiles.Count > 0)
        {
            parts.Add(Pluralize(result.IgnoredDuplicateFiles.Count, "doublon ignoré", "doublons ignorés"));
        }

        return Capitalize(string.Join(" · ", parts));
    }

    private static string Pluralize(int count, string singular, string plural) =>
        $"{count} {(count > 1 ? plural : singular)}";

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}

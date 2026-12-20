using Cinelo.Core.Configuration;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Library;
using Cinelo.Core.Metadata;
using Cinelo.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class MainViewModel(
    CineloSettings settings,
    ILibrarySynchronizer librarySynchronizer,
    IMetadataUpdater metadataUpdater,
    IDialogService dialogService,
    DuelViewModel duel) : ObservableObject
{
    private CancellationToken _lifetimeToken;

    public DuelViewModel Duel { get; } = duel;

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenSettingsCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial double ProgressValue { get; set; }

    [ObservableProperty]
    public partial double ProgressMaximum { get; set; } = 1;

    [ObservableProperty]
    public partial bool IsProgressIndeterminate { get; set; } = true;

    public async Task InitializeAsync(DatabaseMigrationResult migrationResult, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(migrationResult);

        _lifetimeToken = cancellationToken;
        var metadataResult = await RefreshLibraryAsync(migrationResult, cancellationToken);

        if (metadataResult is { IsTmdbConfigured: false } && !cancellationToken.IsCancellationRequested)
        {
            await OpenSettingsAsync();
        }
    }

    [RelayCommand]
    private async Task OpenRankingAsync()
    {
        dialogService.ShowRanking();
        await Duel.ReloadAsync(_lifetimeToken);
    }

    [RelayCommand]
    private void OpenAbout() => dialogService.ShowAbout();

    private bool CanOpenSettings() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanOpenSettings))]
    private async Task OpenSettingsAsync()
    {
        if (dialogService.ShowSettings())
        {
            await Duel.ReloadAsync(_lifetimeToken);
            await RefreshLibraryAsync(null, _lifetimeToken);
        }
    }

    private async Task<MetadataUpdateResult?> RefreshLibraryAsync(
        DatabaseMigrationResult? migrationResult,
        CancellationToken cancellationToken)
    {
        IsBusy = true;
        IsProgressIndeterminate = true;
        StatusMessage = "Lecture du dossier des films...";

        try
        {
            var libraryResult = await librarySynchronizer.SynchronizeAsync(settings.MoviesDirectory, cancellationToken);
            var libraryStatus = FormatStatus(migrationResult, libraryResult);
            StatusMessage = libraryStatus;

            var progress = new Progress<MetadataProgress>(value =>
            {
                IsProgressIndeterminate = false;
                ProgressMaximum = Math.Max(1, value.Total);
                ProgressValue = value.Processed;
                StatusMessage = Capitalize(string.Join(" · ", new[] { libraryStatus, $"infos et affiches : {value.Processed} / {value.Total}" }.Where(part => part.Length > 0)));
            });

            var metadataResult = await metadataUpdater.UpdateAsync(progress, cancellationToken);
            StatusMessage = AppendMetadataStatus(libraryStatus, metadataResult);

            await Duel.ReloadAsync(cancellationToken);
            return metadataResult;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            StatusMessage = $"Erreur : {exception.Message}";
            return null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string AppendMetadataStatus(string libraryStatus, MetadataUpdateResult result)
    {
        var parts = new List<string>();

        if (!result.IsTmdbConfigured)
        {
            parts.Add("clé TMDb manquante");
        }

        if (result.MetadataUpdatedCount > 0)
        {
            parts.Add(Pluralize(result.MetadataUpdatedCount, "fiche TMDb", "fiches TMDb"));
        }

        if (result.PostersSavedCount > 0)
        {
            parts.Add(Pluralize(result.PostersSavedCount, "affiche enregistrée", "affiches enregistrées"));
        }

        if (result.NotFoundCount > 0)
        {
            parts.Add(Pluralize(result.NotFoundCount, "film introuvable sur TMDb", "films introuvables sur TMDb"));
        }

        if (result.FailedCount > 0)
        {
            parts.Add(Pluralize(result.FailedCount, "échec (nouvel essai au prochain lancement)", "échecs (nouvel essai au prochain lancement)"));
        }

        if (result.WithoutPosterCount > 0)
        {
            parts.Add(Pluralize(result.WithoutPosterCount, "film sans affiche", "films sans affiche"));
        }

        return Capitalize(string.Join(" · ", parts));
    }

    private string FormatStatus(DatabaseMigrationResult? migrationResult, LibrarySynchronizationResult result)
    {
        var parts = new List<string>();

        if (migrationResult is { WasUpgraded: true })
        {
            parts.Add($"base mise à jour en version {migrationResult.CurrentVersion}");
        }

        if (!result.IsDirectoryAvailable)
        {
            parts.Add($"dossier {settings.MoviesDirectory} inaccessible, {Pluralize(result.PresentCount, "film connu", "films connus")}");
            return Capitalize(string.Join(" · ", parts));
        }

        if (result.AddedCount > 0)
        {
            parts.Add(Pluralize(result.AddedCount, "nouveau film", "nouveaux films"));
        }

        if (result.ReturnedCount > 0)
        {
            parts.Add(Pluralize(result.ReturnedCount, "film revenu", "films revenus"));
        }

        if (result.UpdatedCount > 0)
        {
            parts.Add(Pluralize(result.UpdatedCount, "film renommé", "films renommés"));
        }

        if (result.MissingCount > 0)
        {
            parts.Add(Pluralize(result.MissingCount, "film disparu", "films disparus"));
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

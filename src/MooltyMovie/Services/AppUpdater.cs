using System.Diagnostics;
using System.IO;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Updates;

namespace MooltyMovie.Services;

public sealed class AppUpdater(MooltyMovieSettings settings, IUpdateClient updateClient, MooltyMoviePaths paths) : IAppUpdater
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(20);

    private static readonly TimeSpan CleanupDelay = TimeSpan.FromSeconds(3);

    public async Task<AppUpdate?> FindAsync(CancellationToken cancellationToken)
    {
        await ClearPreviousAsync(cancellationToken);

        if (StorePackage.IsCurrent
            || !settings.CheckForUpdates
            || InstallationKinds.Detect(Path.GetDirectoryName(Environment.ProcessPath)!) is not { } kind)
        {
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CheckTimeout);
        return await updateClient.FindAsync(Version.Parse(AppInfo.Version), kind, timeout.Token);
    }

    public async Task<ProcessStartInfo> PrepareAsync(AppUpdate update, IProgress<double> progress, CancellationToken cancellationToken)
    {
        var directory = UpdateFiles.DirectoryIn(paths.DataDirectory);
        await Task.Run(() => UpdateFiles.Clear(paths.DataDirectory), cancellationToken);
        Directory.CreateDirectory(directory);

        var filePath = Path.Combine(directory, update.FileName);
        await Task.Run(() => updateClient.DownloadAsync(update, filePath, progress, cancellationToken), cancellationToken);

        if (update.Kind == InstallationKind.Setup)
        {
            var language = TextFormat.Language.Code switch
            {
                AppLanguages.French => "french",
                AppLanguages.Spanish => "spanish",
                AppLanguages.Portuguese => "brazilianportuguese",
                AppLanguages.German => "german",
                AppLanguages.Italian => "italian",
                _ => "english",
            };
            return new ProcessStartInfo(filePath, ["/SILENT", "/NORESTART", $"/LANG={language}", "/RELAUNCH=1"]);
        }

        var installerPath = await Task.Run(() => UpdateFiles.Extract(filePath), cancellationToken);
        var command = new UpdateCommand(Environment.ProcessPath!, Environment.ProcessId, [.. Environment.GetCommandLineArgs().Skip(1)]);
        return new ProcessStartInfo(installerPath, command.ToArguments());
    }

    private async Task ClearPreviousAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(UpdateFiles.DirectoryIn(paths.DataDirectory)))
        {
            return;
        }

        await Task.Delay(CleanupDelay, cancellationToken);

        try
        {
            await Task.Run(() => UpdateFiles.Clear(paths.DataDirectory), cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}

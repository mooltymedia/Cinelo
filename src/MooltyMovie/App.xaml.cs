using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MooltyMovie.Core.Catalog;
using MooltyMovie.Core.Cloud;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Data;
using MooltyMovie.Core.Data.Migrations;
using MooltyMovie.Core.Duels;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Players;
using MooltyMovie.Core.Profiles;
using MooltyMovie.Core.Sync;
using MooltyMovie.Core.Updates;
using MooltyMovie.Services;
using MooltyMovie.ViewModels;
using MooltyMovie.Views;

namespace MooltyMovie;

public partial class App : Application
{
    private static readonly Mutex RunningMutex = new(false, "MooltyMedia.MooltyMovie");

    private static readonly TimeSpan InstanceTimeout = TimeSpan.FromSeconds(10);

    private IHost? _host;

    private InstanceLock? _instanceLock;

    private static string ApplicationDirectory => Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    private static string SettingsDirectory => StorePackage.DataDirectory ?? ApplicationDirectory;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        GC.KeepAlive(RunningMutex);
        TextFormat.Use(AppLanguages.Resolve(null, hasExistingData: false, CultureInfo.CurrentUICulture));

        if (UpdateCommand.Parse(e.Args) is { } updateCommand)
        {
            await InstallUpdateAsync(updateCommand);
            return;
        }

        if (!NativeLibrary.TryLoad("e_sqlite3", typeof(SqliteConnection).Assembly, null, out _))
        {
            Fail(StartupFailure.MissingFiles);
            return;
        }

        var stopping = CancellationToken.None;

        try
        {
            if (await AcquireInstanceAsync(e.Args) is not { } paths)
            {
                return;
            }

            _host = CreateHost(e.Args, paths);
            await _host.StartAsync();
            stopping = _host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;

            var migrationResult = await _host.Services.GetRequiredService<IDatabaseMigrator>().MigrateAsync(stopping);
            if (_host.Services.GetService<AutomaticBackup>() is { } backup && await OfferBackupAsync(backup, stopping))
            {
                migrationResult = new DatabaseMigrationResult(migrationResult.CurrentVersion, migrationResult.CurrentVersion, null);
            }

            await _host.Services.GetRequiredService<SyncService>().InitializeAsync($"{Environment.MachineName}|{paths.DatabasePath}", stopping);

            var players = _host.Services.GetRequiredService<PlayersService>();
            await players.InitializeAsync(stopping);

            MainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow.Show();

            await _host.Services.GetRequiredService<MainViewModel>().InitializeAsync(migrationResult, stopping);
            _host.Services.GetService<AutomaticBackup>()?.Start();
            await AskToShareScoresAsync(players, stopping);
            _ = Task.Run(() => players.RunAsync(stopping), stopping);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Fail(StartupFailure.Describe(exception, SettingsDirectory));
        }
    }

    private static async Task<bool> OfferBackupAsync(AutomaticBackup backup, CancellationToken cancellationToken)
    {
        CloudBackupEntry? entry;
        try
        {
            entry = await backup.FindToOfferAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Trace.TraceError(exception.ToString());
            return false;
        }

        var isAccepted = entry is not null && ConfirmRestore(entry.Info);
        if (isAccepted)
        {
            try
            {
                await backup.RestoreAsync(entry!, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Trace.TraceError(exception.ToString());
                MessageBox.Show(TextFormat.Fill(Strings.Backup_Failed, exception.Message), "MooltyMovie", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        backup.Confirm();
        return isAccepted;
    }

    private async Task AskToShareScoresAsync(PlayersService players, CancellationToken cancellationToken)
    {
        if (players is { IsAvailable: true, NeedsAnswer: true } && MainWindow is { } window)
        {
            var answer = MessageBox.Show(
                window, $"{Strings.Players_ShareTitle}\n\n{Strings.Players_Question}", "MooltyMovie", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            await players.AnswerAsync(answer == MessageBoxResult.Yes, cancellationToken);
        }
    }

    private static bool ConfirmRestore(CloudBackupInfo info)
    {
        var message = TextFormat.Fill(
            Strings.Backup_Offer,
            TextFormat.Count(info.ProfileCount, Strings.Count_Profiles_One, Strings.Count_Profiles_Other),
            TextFormat.Count(info.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other),
            info.SavedAt.ToLocalTime());
        return MessageBox.Show(message, "MooltyMovie", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }

    private static string ReadInstanceName(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();
        return configuration[$"{MooltyMovieSettings.SectionName}:InstanceName"]
            ?? (InstallationKinds.Detect(ApplicationDirectory) is null ? InstanceLock.DevelopmentName : string.Empty);
    }

    private async Task<MooltyMoviePaths?> AcquireInstanceAsync(string[] args)
    {
        ForegroundWindow.AllowOtherProcesses();
        MooltyMoviePaths? paths = null;
        var result = await Task.Run(() => InstanceLock.AcquireOrShowExisting(
            ReadInstanceName(args),
            () => (paths = ReadPaths(args)).DataDirectory,
            InstanceTimeout));
        if (result.Lock is null)
        {
            if (!result.ExistingWasShown)
            {
                MessageBox.Show(Strings.Startup_AlreadyOpen, "MooltyMovie", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            Shutdown();
            return null;
        }

        _instanceLock = result.Lock;
        _instanceLock.OnShowRequested(confirm => Dispatcher.BeginInvoke(() =>
        {
            if (MainWindow is { IsVisible: true } window)
            {
                ForegroundWindow.Show(window);
            }

            confirm();
        }));
        return paths;
    }

    private async Task InstallUpdateAsync(UpdateCommand command)
    {
        try
        {
            await command.InstallAsync(ApplicationDirectory);
        }
        catch (Exception exception)
        {
            MessageBox.Show(TextFormat.Fill(Strings.Update_InstallFailed, exception.Message), "MooltyMovie", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        Process.Start(new ProcessStartInfo(command.ExecutablePath, command.Arguments))?.Dispose();
        Shutdown();
    }

    private void Fail(string message)
    {
        MessageBox.Show(message, "MooltyMovie", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            var restarter = _host.Services.GetRequiredService<AppRestarter>();
            _host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            if (_host.Services.GetService<AutomaticBackup>() is { } backup)
            {
                Task.Run(backup.StopAsync).Wait(TimeSpan.FromSeconds(5));
            }

            _host.Dispose();
            RunningMutex.Dispose();
            _instanceLock?.Dispose();
            restarter.StartNextIfRequested();
        }

        base.OnExit(e);
    }

    private static MooltyMoviePaths ReadPaths(string[] args)
    {
        var settingsDirectory = SettingsDirectory;
        var applicationSettingsFilePath = Path.Combine(settingsDirectory, MooltyMovieSettingsFile.FileName);
        MooltyMovieSettingsFile.EnsureExists(applicationSettingsFilePath);

        var bootstrapConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(MooltyMovieSettingsFile.ReadLegacy(applicationSettingsFilePath))
            .AddJsonFile(applicationSettingsFilePath, optional: false, reloadOnChange: false)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();
        var bootstrapSettings = bootstrapConfiguration.GetSection(MooltyMovieSettings.SectionName).Get<MooltyMovieSettings>()
            ?? new MooltyMovieSettings();
        return MooltyMoviePaths.FromSettings(bootstrapSettings, settingsDirectory);
    }

    private static IHost CreateHost(string[] args, MooltyMoviePaths paths)
    {
        var applicationSettingsFilePath = Path.Combine(SettingsDirectory, MooltyMovieSettingsFile.FileName);
        paths.EnsureDirectoriesExist();

        var dataSettingsFilePath = Path.Combine(paths.DataDirectory, MooltyMovieSettingsFile.FileName);
        var hasSeparateDataSettings = !string.Equals(
            Path.GetFullPath(dataSettingsFilePath),
            Path.GetFullPath(applicationSettingsFilePath),
            StringComparison.OrdinalIgnoreCase);

        if (hasSeparateDataSettings)
        {
            MooltyMovieSettingsFile.EnsureExists(dataSettingsFilePath, includeDataDirectory: false);
        }

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = ApplicationDirectory,
        });

        builder.Configuration
            .AddInMemoryCollection(MooltyMovieSettingsFile.ReadLegacy(applicationSettingsFilePath))
            .AddJsonFile(applicationSettingsFilePath, optional: false, reloadOnChange: false);

        if (hasSeparateDataSettings)
        {
            builder.Configuration
                .AddInMemoryCollection(MooltyMovieSettingsFile.ReadLegacy(dataSettingsFilePath))
                .AddJsonFile(dataSettingsFilePath, optional: false, reloadOnChange: false);
        }

        builder.Configuration
            .AddEnvironmentVariables()
            .AddCommandLine(args);

        builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);

        var settings = builder.Configuration.GetSection(MooltyMovieSettings.SectionName).Get<MooltyMovieSettings>()
            ?? new MooltyMovieSettings();
        var settingsFilePath = hasSeparateDataSettings ? dataSettingsFilePath : applicationSettingsFilePath;
        ApplyLanguage(settings, settingsFilePath, File.Exists(paths.DatabasePath));

        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(new MooltyMovieSettingsLocation(settingsFilePath));
        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ISqliteConnectionFactory>(new SqliteConnectionFactory(paths.DatabasePath));
        builder.Services.AddSingleton<IDatabaseMigrator>(services => new DatabaseMigrator(
            services.GetRequiredService<ISqliteConnectionFactory>(),
            paths.BackupsDirectory,
            services.GetRequiredService<TimeProvider>()));

        builder.Services.AddHttpClient(UpdateClient.HttpClientName, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
            client.Timeout = TimeSpan.FromMinutes(1);
        });
        builder.Services.AddSingleton<IUpdateClient, UpdateClient>();

        builder.Services.AddSingleton<ProfileContext>();
        builder.Services.AddSingleton<IProfileRepository, ProfileRepository>();
        builder.Services.AddSingleton<IMovieRepository, MovieRepository>();
        AddSync(builder.Services, settings, paths);
        AddPlayers(builder.Services, settings);
        AddBackup(builder.Services, settings, paths);
        builder.Services.AddSingleton<ICatalogSynchronizer, CatalogSynchronizer>();

        builder.Services.AddSingleton(Random.Shared);
        builder.Services.AddSingleton<DuelPairSelector>();
        builder.Services.AddSingleton<IDuelRepository, DuelRepository>();
        builder.Services.AddSingleton<IDuelService, DuelService>();

        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<AppRestarter>();
        builder.Services.AddSingleton<IAppRestarter>(services => services.GetRequiredService<AppRestarter>());
        builder.Services.AddSingleton<IAppUpdater, AppUpdater>();
        builder.Services.AddSingleton<UpdateViewModel>();
        builder.Services.AddSingleton<IPosterImageLoader, PosterImageLoader>();
        builder.Services.AddSingleton<ISoundPlayer, SoundPlayer>();
        builder.Services.AddSingleton<DuelViewModel>();
        builder.Services.AddTransient<RankingViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<AboutViewModel>();
        builder.Services.AddTransient<ProfilesViewModel>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        return builder.Build();
    }

    private static void AddSync(IServiceCollection services, MooltyMovieSettings settings, MooltyMoviePaths paths)
    {
        var address = string.IsNullOrWhiteSpace(settings.SyncServer) ? AppInfo.SyncServer : settings.SyncServer;
        if (HttpSyncServer.ParseAddress(address) is { } server)
        {
            services.AddSingleton<ISyncServer>(_ => new HttpSyncServer(CreateServerClient(server)));
        }

        services.AddSingleton<ISyncStore, SyncStore>();
        services.AddSingleton(provider => new SyncService(
            provider.GetRequiredService<ISyncStore>(),
            provider.GetService<ISyncServer>(),
            paths.BackupsDirectory,
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<SyncRunner>();
        services.AddSingleton<DeviceLinkViewModel>();
    }

    private static void AddPlayers(IServiceCollection services, MooltyMovieSettings settings)
    {
        var address = string.IsNullOrWhiteSpace(settings.PlayersServer) ? AppInfo.PlayersServer : settings.PlayersServer;
        if (HttpSyncServer.ParseAddress(address) is { } server)
        {
            services.AddSingleton<IPlayersServer>(_ => new HttpPlayersServer(CreateServerClient(server)));
        }

        services.AddSingleton<PlayersStore>();
        services.AddSingleton(provider => new PlayersService(
            provider.GetRequiredService<PlayersStore>(),
            provider.GetService<IPlayersServer>(),
            provider.GetRequiredService<TimeProvider>()));
    }

    private static HttpClient CreateServerClient(Uri server)
    {
        var client = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
        {
            BaseAddress = server,
            Timeout = TimeSpan.FromMinutes(1),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
        return client;
    }

    private static void AddBackup(IServiceCollection services, MooltyMovieSettings settings, MooltyMoviePaths paths)
    {
        var directory = string.IsNullOrWhiteSpace(settings.BackupDirectory) ? StorePackage.BackupDirectory : settings.BackupDirectory;
        if (directory is not null)
        {
            services.AddSingleton(provider => new AutomaticBackup(
                directory,
                paths,
                provider.GetRequiredService<ISqliteConnectionFactory>(),
                provider.GetRequiredService<IDatabaseMigrator>(),
                provider.GetRequiredService<TimeProvider>()));
        }
    }

    private static void ApplyLanguage(MooltyMovieSettings settings, string settingsFilePath, bool hasExistingData)
    {
        var language = AppLanguages.Resolve(settings.Language, hasExistingData, CultureInfo.CurrentUICulture);
        TextFormat.Use(language);

        if (!hasExistingData && settings.Language != language.Code)
        {
            MooltyMovieSettingsFile.SaveLanguage(settingsFilePath, language.Code);
        }

        settings.Language = language.Code;
    }
}

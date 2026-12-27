using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using Cinelo.Core.Catalog;
using Cinelo.Core.Configuration;
using Cinelo.Core.Data;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Duels;
using Cinelo.Core.Exchange;
using Cinelo.Core.Library;
using Cinelo.Core.Localization;
using Cinelo.Core.Metadata;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Core.Sync;
using Cinelo.Core.Tmdb;
using Cinelo.Core.Updates;
using Cinelo.Services;
using Cinelo.ViewModels;
using Cinelo.Views;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cinelo;

public partial class App : Application
{
    private static readonly Mutex RunningMutex = new(false, "MooltyMedia.Cinelo");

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
            var paths = ReadPaths(e.Args);
            if (!await AcquireInstanceAsync(paths.DataDirectory))
            {
                return;
            }

            _host = CreateHost(e.Args, paths);
            await _host.StartAsync();
            stopping = _host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;

            var migrationResult = await _host.Services.GetRequiredService<IDatabaseMigrator>().MigrateAsync(stopping);
            await _host.Services.GetRequiredService<SyncService>().InitializeAsync($"{Environment.MachineName}|{paths.DatabasePath}", stopping);

            MainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow.Show();

            await _host.Services.GetRequiredService<MainViewModel>().InitializeAsync(migrationResult, stopping);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Fail(StartupFailure.Describe(exception, SettingsDirectory));
        }
    }

    private async Task<bool> AcquireInstanceAsync(string dataDirectory)
    {
        ForegroundWindow.AllowOtherProcesses();
        var result = await Task.Run(() => InstanceLock.AcquireOrShowExisting(dataDirectory, InstanceTimeout));
        if (result.Lock is null)
        {
            if (!result.ExistingWasShown)
            {
                MessageBox.Show(Strings.Startup_AlreadyOpen, "Cinelo", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            Shutdown();
            return false;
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
        return true;
    }

    private async Task InstallUpdateAsync(UpdateCommand command)
    {
        try
        {
            await command.InstallAsync(ApplicationDirectory);
        }
        catch (Exception exception)
        {
            MessageBox.Show(TextFormat.Fill(Strings.Update_InstallFailed, exception.Message), "Cinelo", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        Process.Start(new ProcessStartInfo(command.ExecutablePath, command.Arguments))?.Dispose();
        Shutdown();
    }

    private void Fail(string message)
    {
        MessageBox.Show(message, "Cinelo", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            var restarter = _host.Services.GetRequiredService<AppRestarter>();
            _host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            _host.Dispose();
            RunningMutex.Dispose();
            _instanceLock?.Dispose();
            restarter.StartNextIfRequested();
        }

        base.OnExit(e);
    }

    private static CineloPaths ReadPaths(string[] args)
    {
        var settingsDirectory = SettingsDirectory;
        var applicationSettingsFilePath = Path.Combine(settingsDirectory, CineloSettingsFile.FileName);
        CineloSettingsFile.EnsureExists(applicationSettingsFilePath);

        var bootstrapConfiguration = new ConfigurationBuilder()
            .AddJsonFile(applicationSettingsFilePath, optional: false, reloadOnChange: false)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();
        var bootstrapSettings = bootstrapConfiguration.GetSection(CineloSettings.SectionName).Get<CineloSettings>()
            ?? new CineloSettings();
        return CineloPaths.FromSettings(bootstrapSettings, settingsDirectory);
    }

    private static IHost CreateHost(string[] args, CineloPaths paths)
    {
        var applicationSettingsFilePath = Path.Combine(SettingsDirectory, CineloSettingsFile.FileName);
        paths.EnsureDirectoriesExist();

        var dataSettingsFilePath = Path.Combine(paths.DataDirectory, CineloSettingsFile.FileName);
        var hasSeparateDataSettings = !string.Equals(
            Path.GetFullPath(dataSettingsFilePath),
            Path.GetFullPath(applicationSettingsFilePath),
            StringComparison.OrdinalIgnoreCase);

        if (hasSeparateDataSettings)
        {
            CineloSettingsFile.EnsureExists(dataSettingsFilePath, includeDataDirectory: false);
        }

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = ApplicationDirectory,
        });

        builder.Configuration.AddJsonFile(applicationSettingsFilePath, optional: false, reloadOnChange: false);

        if (hasSeparateDataSettings)
        {
            builder.Configuration.AddJsonFile(dataSettingsFilePath, optional: false, reloadOnChange: false);
        }

        builder.Configuration
            .AddEnvironmentVariables()
            .AddCommandLine(args);

        builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);

        var settings = builder.Configuration.GetSection(CineloSettings.SectionName).Get<CineloSettings>()
            ?? new CineloSettings();
        var settingsFilePath = hasSeparateDataSettings ? dataSettingsFilePath : applicationSettingsFilePath;
        ApplyLanguage(settings, settingsFilePath, File.Exists(paths.DatabasePath));

        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(new CineloSettingsLocation(settingsFilePath));
        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ISqliteConnectionFactory>(new SqliteConnectionFactory(paths.DatabasePath));
        builder.Services.AddSingleton<IDatabaseMigrator>(services => new DatabaseMigrator(
            services.GetRequiredService<ISqliteConnectionFactory>(),
            paths.BackupsDirectory,
            services.GetRequiredService<TimeProvider>()));

        builder.Services
            .AddHttpClient(TmdbClient.HttpClientName, client =>
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
                client.Timeout = TimeSpan.FromMinutes(2);
            })
            .AddStandardResilienceHandler();

        builder.Services.AddHttpClient(UpdateClient.HttpClientName, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
            client.Timeout = TimeSpan.FromMinutes(1);
        });
        builder.Services.AddSingleton<IUpdateClient, UpdateClient>();

        builder.Services.AddSingleton<ProfileContext>();
        builder.Services.AddSingleton<IProfileRepository, ProfileRepository>();
        builder.Services.AddSingleton<IMovieRepository, MovieRepository>();
        builder.Services.AddSingleton<IProfileExchange>(services => new ProfileExchange(
            services.GetRequiredService<ISqliteConnectionFactory>(),
            services.GetRequiredService<IProfileRepository>(),
            services.GetRequiredService<IMovieRepository>(),
            paths.BackupsDirectory,
            services.GetRequiredService<TimeProvider>()));
        AddSync(builder.Services, settings, paths);
        builder.Services.AddSingleton<ILibrarySynchronizer, LibrarySynchronizer>();
        builder.Services.AddSingleton<ICatalogSynchronizer, CatalogSynchronizer>();
        builder.Services.AddSingleton<ITmdbClient, TmdbClient>();
        builder.Services.AddSingleton<IMetadataUpdater, MetadataUpdater>();

        builder.Services.AddSingleton(Random.Shared);
        builder.Services.AddSingleton<DuelPairSelector>();
        builder.Services.AddSingleton<IDuelRepository, DuelRepository>();
        builder.Services.AddSingleton<IDuelService, DuelService>();

        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<AppRestarter>();
        builder.Services.AddSingleton<IAppRestarter>(services => services.GetRequiredService<AppRestarter>());
        builder.Services.AddSingleton<IAppUpdater, AppUpdater>();
        builder.Services.AddSingleton<UpdateViewModel>();
        builder.Services.AddSingleton<MoviePosterResolver>();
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

    private static void AddSync(IServiceCollection services, CineloSettings settings, CineloPaths paths)
    {
        var address = string.IsNullOrWhiteSpace(settings.SyncServer) ? AppInfo.SyncServer : settings.SyncServer;
        if (HttpSyncServer.ParseAddress(address) is { } server)
        {
            services.AddSingleton<ISyncServer>(_ =>
            {
                var client = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
                {
                    BaseAddress = server,
                    Timeout = TimeSpan.FromMinutes(1),
                };
                client.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
                return new HttpSyncServer(client);
            });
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

    private static void ApplyLanguage(CineloSettings settings, string settingsFilePath, bool hasExistingData)
    {
        var language = AppLanguages.Resolve(settings.Language, hasExistingData, CultureInfo.CurrentUICulture);
        TextFormat.Use(language);

        if (!hasExistingData && settings.Language != language.Code)
        {
            CineloSettingsFile.SaveLanguage(settingsFilePath, language.Code);
        }

        settings.Language = language.Code;
    }
}

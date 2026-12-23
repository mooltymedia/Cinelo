using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Cinelo.Core.Catalog;
using Cinelo.Core.Configuration;
using Cinelo.Core.Data;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Duels;
using Cinelo.Core.Library;
using Cinelo.Core.Metadata;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Core.Tmdb;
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

    private IHost? _host;

    private static string ApplicationDirectory => Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        GC.KeepAlive(RunningMutex);

        if (!NativeLibrary.TryLoad("e_sqlite3", typeof(SqliteConnection).Assembly, null, out _))
        {
            Fail(StartupFailure.MissingFiles);
            return;
        }

        var stopping = CancellationToken.None;

        try
        {
            _host = CreateHost(e.Args);
            await _host.StartAsync();
            stopping = _host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;

            var migrationResult = await _host.Services.GetRequiredService<IDatabaseMigrator>().MigrateAsync(stopping);

            MainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow.Show();

            await _host.Services.GetRequiredService<MainViewModel>().InitializeAsync(migrationResult, stopping);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Fail(StartupFailure.Describe(exception, ApplicationDirectory));
        }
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
            _host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            _host.Dispose();
        }

        base.OnExit(e);
    }

    private static IHost CreateHost(string[] args)
    {
        var applicationDirectory = ApplicationDirectory;
        var applicationSettingsFilePath = Path.Combine(applicationDirectory, CineloSettingsFile.FileName);
        CineloSettingsFile.EnsureExists(applicationSettingsFilePath);

        var bootstrapConfiguration = new ConfigurationBuilder()
            .AddJsonFile(applicationSettingsFilePath, optional: false, reloadOnChange: false)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();
        var bootstrapSettings = bootstrapConfiguration.GetSection(CineloSettings.SectionName).Get<CineloSettings>()
            ?? new CineloSettings();
        var paths = CineloPaths.FromSettings(bootstrapSettings, applicationDirectory);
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
            ContentRootPath = applicationDirectory,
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

        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(new CineloSettingsLocation(
            hasSeparateDataSettings ? dataSettingsFilePath : applicationSettingsFilePath));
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

        builder.Services.AddSingleton<ProfileContext>();
        builder.Services.AddSingleton<IProfileRepository, ProfileRepository>();
        builder.Services.AddSingleton<IMovieRepository, MovieRepository>();
        builder.Services.AddSingleton<ILibrarySynchronizer, LibrarySynchronizer>();
        builder.Services.AddSingleton<ICatalogSynchronizer, CatalogSynchronizer>();
        builder.Services.AddSingleton<ITmdbClient, TmdbClient>();
        builder.Services.AddSingleton<IMetadataUpdater, MetadataUpdater>();

        builder.Services.AddSingleton(Random.Shared);
        builder.Services.AddSingleton<DuelPairSelector>();
        builder.Services.AddSingleton<IDuelRepository, DuelRepository>();
        builder.Services.AddSingleton<IDuelService, DuelService>();

        builder.Services.AddSingleton<IDialogService, DialogService>();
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
}

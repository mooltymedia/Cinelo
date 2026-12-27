using System.Globalization;
using System.Reflection;
using Cinelo.Core.Cloud;
using Cinelo.Core.Catalog;
using Cinelo.Core.Configuration;
using Cinelo.Core.Data;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Duels;
using Cinelo.Core.Exchange;
using Cinelo.Core.Localization;
using Cinelo.Core.Metadata;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Core.Sync;
using Cinelo.Core.Tmdb;
using Cinelo.Services;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
#if DEBUG
        System.Diagnostics.Trace.Listeners.Add(new System.Diagnostics.ConsoleTraceListener());
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Console.WriteLine(e.ExceptionObject);
#endif
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });
#if ANDROID || IOS
        builder.ConfigureMauiHandlers(handlers => handlers.AddHandler<QrScannerView, QrScannerHandler>());
#endif

        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("Borderless", (handler, _) =>
        {
#if ANDROID
            handler.PlatformView.Background = null;
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                handler.PlatformView.TextCursorDrawable?.SetTint(unchecked((int)0xFFE5A00D));
            }
#elif IOS
            handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
            handler.PlatformView.TintColor = UIKit.UIColor.FromRGB(229, 160, 13);
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });

        var paths = new CineloPaths(DataDirectory, PostersDirectory);
        paths.EnsureDirectoriesExist();
#if IOS
        Foundation.NSFileManager.SetSkipBackupAttribute(paths.PostersDirectory, true);
#endif

        var language = AppLanguages.Resolve(
            Environment.GetEnvironmentVariable("Cinelo__Language") ?? string.Empty,
            false,
            CultureInfo.CurrentUICulture);
        TextFormat.Use(language);

        var settings = new CineloSettings
        {
            Language = language.Code,
            Animations = true,
        };
        MobileSettings.Load(settings, Preferences.Default);

        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ISqliteConnectionFactory>(new SqliteConnectionFactory(paths.DatabasePath));
        builder.Services.AddSingleton<IDatabaseMigrator>(services => new DatabaseMigrator(
            services.GetRequiredService<ISqliteConnectionFactory>(),
            paths.BackupsDirectory,
            services.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<ProfileContext>();
        builder.Services.AddSingleton<IProfileRepository, ProfileRepository>();
        builder.Services.AddSingleton<IMovieRepository, MovieRepository>();
        builder.Services.AddSingleton<IProfileExchange>(services => new ProfileExchange(
            services.GetRequiredService<ISqliteConnectionFactory>(),
            services.GetRequiredService<IProfileRepository>(),
            services.GetRequiredService<IMovieRepository>(),
            paths.BackupsDirectory,
            services.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<ProfileFileTransfer>();
        builder.Services.AddSingleton<ICatalogSynchronizer, CatalogSynchronizer>();
        builder.Services.AddSingleton(Random.Shared);
        builder.Services.AddSingleton<DuelPairSelector>();
        builder.Services.AddSingleton<IDuelRepository, DuelRepository>();
        builder.Services.AddSingleton<IDuelService, DuelService>();
        builder.Services.AddSingleton<IPosterImageLoader, PosterImageLoader>();
        builder.Services.AddSingleton<ISoundPlayer, MobileSoundPlayer>();
        builder.Services.AddSingleton(Preferences.Default);
        builder.Services.AddSingleton(SecureStorage.Default);
        builder.Services.AddSingleton<MobileSettings>();
        AddTmdb(builder.Services);
        builder.Services.AddSingleton(CreateCloudStore());
        builder.Services.AddSingleton(services => new CloudBackup(
            services.GetRequiredService<ICloudStore>(),
            services.GetRequiredService<ISqliteConnectionFactory>(),
            services.GetRequiredService<IDatabaseMigrator>(),
            services.GetRequiredService<MobileSettings>().InstallationId,
            Path.Combine(FileSystem.CacheDirectory, "backup"),
            paths.BackupsDirectory,
            services.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<MobileBackup>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddSingleton<DuelViewModel>();
        builder.Services.AddSingleton<MoviePosterResolver>();
        builder.Services.AddTransient<RankingViewModel>();
        builder.Services.AddTransient<RankingPage>();
        builder.Services.AddSingleton<ProfileSwitcher>();
        AddSync(builder.Services, paths);
        builder.Services.AddTransient<DevicesPage>();
        builder.Services.AddTransient<ProfilesPage>();
        builder.Services.AddSingleton<AppStartup>();
        builder.Services.AddSingleton<DuelPage>();

        return builder.Build();
    }

    private static void AddTmdb(IServiceCollection services)
    {
        var client = services.AddHttpClient(TmdbClient.HttpClientName, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"Cinelo/{AppInfo.Current.VersionString}");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
#if DEBUG
        if (Environment.GetEnvironmentVariable(FolderTmdbHandler.Variable) is { Length: > 0 } directory)
        {
            client.ConfigurePrimaryHttpMessageHandler(() => new FolderTmdbHandler(directory));
        }
#endif
        services.AddSingleton<ITmdbClient, TmdbClient>();
        services.AddSingleton<IMetadataUpdater, MetadataUpdater>();
        services.AddSingleton<PosterUpdater>();
    }

    private static void AddSync(IServiceCollection services, CineloPaths paths)
    {
        var address = typeof(MauiProgram).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(metadata => metadata.Key == "CineloSyncServer")?.Value;
#if DEBUG
        address = Environment.GetEnvironmentVariable("Cinelo__SyncServer") ?? address;
#endif
        if (HttpSyncServer.ParseAddress(address) is { } server)
        {
            services.AddSingleton<ISyncServer>(_ =>
            {
                var client = new HttpClient { BaseAddress = server, Timeout = TimeSpan.FromMinutes(1) };
                client.DefaultRequestHeaders.UserAgent.ParseAdd($"Cinelo/{AppInfo.Current.VersionString}");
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
        services.AddSingleton<MobileSync>();
    }

    private static ICloudStore CreateCloudStore()
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable(FolderCloudStore.Variable) is { Length: > 0 } directory)
        {
            return new FolderCloudStore(directory);
        }
#endif
#if IOS
        return new ICloudKeyValueStore();
#else
        return new NoCloudStore();
#endif
    }

#if WINDOWS
    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");
#else
    private static string DataDirectory => FileSystem.AppDataDirectory;
#endif

#if ANDROID
    private static string? PostersDirectory => Path.Combine(Platform.AppContext.NoBackupFilesDir!.AbsolutePath, "posters");
#else
    private static string? PostersDirectory => null;
#endif
}

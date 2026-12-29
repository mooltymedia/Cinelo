using System.Globalization;
using System.Reflection;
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
using MooltyMovie.Services;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Mobile;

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
                handler.PlatformView.TextCursorDrawable?.SetTint(unchecked((int)0xFFF5A623));
            }
#elif IOS
            handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
            handler.PlatformView.TintColor = UIKit.UIColor.FromRGB(245, 166, 35);
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });

        var paths = new MooltyMoviePaths(DataDirectory);
        paths.EnsureDirectoriesExist();

        var language = AppLanguages.Resolve(
            Environment.GetEnvironmentVariable("MooltyMovie__Language") ?? string.Empty,
            false,
            CultureInfo.CurrentUICulture);
        TextFormat.Use(language);

        var settings = new MooltyMovieSettings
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
        builder.Services.AddSingleton<ICatalogSynchronizer, CatalogSynchronizer>();
        builder.Services.AddSingleton(Random.Shared);
        builder.Services.AddSingleton<DuelPairSelector>();
        builder.Services.AddSingleton<IDuelRepository, DuelRepository>();
        builder.Services.AddSingleton<IDuelService, DuelService>();
        builder.Services.AddSingleton<IPosterImageLoader, PosterImageLoader>();
        builder.Services.AddSingleton<ISoundPlayer, MobileSoundPlayer>();
        builder.Services.AddSingleton(Preferences.Default);
        builder.Services.AddSingleton<MobileSettings>();
        builder.Services.AddSingleton(CreateCloudStore());
        builder.Services.AddSingleton(services => new CloudBackup(
            services.GetRequiredService<ICloudStore>(),
            services.GetRequiredService<ISqliteConnectionFactory>(),
            services.GetRequiredService<IDatabaseMigrator>(),
            services.GetRequiredService<MobileSettings>().InstallationId,
            Path.Combine(FileSystem.CacheDirectory, "backup"),
            paths.BackupsDirectory,
            services.GetRequiredService<TimeProvider>(),
            state: services.GetRequiredService<MobileSettings>(),
            keyring: CreateBackupKeyring()));
        builder.Services.AddSingleton<MobileBackup>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddSingleton<DuelViewModel>();
        builder.Services.AddTransient<RankingViewModel>();
        builder.Services.AddTransient<RankingPage>();
        builder.Services.AddSingleton<ProfileSwitcher>();
        AddSync(builder.Services, paths);
        AddPlayers(builder.Services);
        builder.Services.AddTransient<DevicesPage>();
        builder.Services.AddTransient<ProfilesPage>();
        builder.Services.AddSingleton<AppStartup>();
        builder.Services.AddSingleton<DuelPage>();

        return builder.Build();
    }

    private static void AddSync(IServiceCollection services, MooltyMoviePaths paths)
    {
        if (ReadServer("SyncServer") is { } server)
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
        services.AddSingleton<MobileSync>();
    }

    private static void AddPlayers(IServiceCollection services)
    {
        if (ReadServer("PlayersServer") is { } server)
        {
            services.AddSingleton<IPlayersServer>(_ => new HttpPlayersServer(CreateServerClient(server)));
        }

        services.AddSingleton<PlayersStore>();
        services.AddSingleton(provider => new PlayersService(
            provider.GetRequiredService<PlayersStore>(),
            provider.GetService<IPlayersServer>(),
            provider.GetRequiredService<TimeProvider>()));
    }

    private static Uri? ReadServer(string name)
    {
        var address = typeof(MauiProgram).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(metadata => metadata.Key == $"MooltyMovie{name}")?.Value;
#if DEBUG
        address = Environment.GetEnvironmentVariable($"MooltyMovie__{name}") ?? address;
#endif
        return HttpSyncServer.ParseAddress(address);
    }

    private static HttpClient CreateServerClient(Uri server)
    {
        var client = new HttpClient { BaseAddress = server, Timeout = TimeSpan.FromMinutes(1) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"MooltyMovie/{AppInfo.Current.VersionString}");
        return client;
    }

    private static ICloudStore CreateCloudStore()
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("MooltyMovie__CloudDirectory") is { Length: > 0 } directory)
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

    private static IBackupKeyring? CreateBackupKeyring()
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("MooltyMovie__CloudDirectory") is { Length: > 0 } directory)
        {
            return new FolderKeyring(Path.Combine(directory, "Clés"));
        }
#endif
#if IOS
        return new ICloudKeychain();
#else
        return null;
#endif
    }

#if WINDOWS
    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");
#else
    private static string DataDirectory => FileSystem.AppDataDirectory;
#endif
}

using System.IO;
using System.Windows;
using Cinelo.Core.Configuration;
using Cinelo.Core.Data;
using Cinelo.Core.Data.Migrations;
using Cinelo.Core.Library;
using Cinelo.Core.Movies;
using Cinelo.ViewModels;
using Cinelo.Views;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cinelo;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _host = CreateHost(e.Args);
            await _host.StartAsync();

            var migrationResult = await _host.Services.GetRequiredService<IDatabaseMigrator>().MigrateAsync();

            MainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow.Show();

            await _host.Services.GetRequiredService<MainViewModel>().InitializeAsync(migrationResult);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Cinelo n'a pas pu démarrer.{Environment.NewLine}{Environment.NewLine}{exception.Message}",
                "Cinelo",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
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
        var applicationDirectory = AppContext.BaseDirectory;
        var settingsFilePath = Path.Combine(applicationDirectory, CineloSettingsFile.FileName);
        CineloSettingsFile.EnsureExists(settingsFilePath);

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = applicationDirectory,
        });

        builder.Configuration
            .AddJsonFile(settingsFilePath, optional: false, reloadOnChange: false)
            .AddEnvironmentVariables()
            .AddCommandLine(args);

        var settings = builder.Configuration.GetSection(CineloSettings.SectionName).Get<CineloSettings>()
            ?? new CineloSettings();
        var paths = CineloPaths.FromSettings(settings, applicationDirectory);
        paths.EnsureDirectoriesExist();

        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ISqliteConnectionFactory>(new SqliteConnectionFactory(paths.DatabasePath));
        builder.Services.AddSingleton<IDatabaseMigrator>(services => new DatabaseMigrator(
            services.GetRequiredService<ISqliteConnectionFactory>(),
            paths.BackupsDirectory,
            services.GetRequiredService<TimeProvider>()));

        builder.Services.AddSingleton<IMovieRepository, MovieRepository>();
        builder.Services.AddSingleton<ILibrarySynchronizer, LibrarySynchronizer>();

        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        return builder.Build();
    }
}

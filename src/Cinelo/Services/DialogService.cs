using System.IO;
using System.Windows;
using Cinelo.ViewModels;
using Cinelo.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace Cinelo.Services;

public sealed class DialogService(IServiceProvider services) : IDialogService
{
    public bool ShowSettings()
    {
        var window = new SettingsWindow(services.GetRequiredService<SettingsViewModel>())
        {
            Owner = Application.Current.MainWindow,
        };

        return window.ShowDialog() == true;
    }

    public void ShowRanking()
    {
        var window = new RankingWindow(services.GetRequiredService<RankingViewModel>())
        {
            Owner = Application.Current.MainWindow,
        };

        window.ShowDialog();
    }

    public void ShowAbout()
    {
        var window = new AboutWindow(services.GetRequiredService<AboutViewModel>())
        {
            Owner = Application.Current.MainWindow,
        };

        window.ShowDialog();
    }

    public bool ShowProfiles()
    {
        var window = new ProfilesWindow(services.GetRequiredService<ProfilesViewModel>())
        {
            Owner = Application.Current.MainWindow,
        };

        return window.ShowDialog() == true;
    }

    public bool Confirm(string message) =>
        MessageBox.Show(
            Application.Current.MainWindow,
            message,
            "Cinelo",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No) == MessageBoxResult.Yes;

    public string? PickFolder(string title, string? initialDirectory)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false,
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FolderName : null;
    }
}

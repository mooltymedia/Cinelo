using System.IO;
using System.Windows;
using Cinelo.Core.Exchange;
using Cinelo.Core.Localization;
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

    public ProfilesDialogResult ShowProfiles()
    {
        var viewModel = services.GetRequiredService<ProfilesViewModel>();
        var window = new ProfilesWindow(viewModel)
        {
            Owner = Application.Current.MainWindow,
        };

        var hasChanges = window.ShowDialog() == true;
        return new ProfilesDialogResult(hasChanges, viewModel.ImportedProfileId, viewModel.ResetProfileIds);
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

    public string? PickProfileFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.Exchange_Import,
            Filter = ProfileFileFilter,
        };

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public string? PickProfileDestination(string fileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = Strings.Exchange_Export,
            Filter = ProfileFileFilter,
            DefaultExt = ProfileFile.Extension,
            FileName = fileName,
        };

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    private static string ProfileFileFilter => $"{Strings.Exchange_FileType} (*{ProfileFile.Extension})|*{ProfileFile.Extension}";
}

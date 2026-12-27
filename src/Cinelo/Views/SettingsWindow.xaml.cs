using System.Diagnostics;
using System.Windows;
using Cinelo.Core.Localization;
using Cinelo.Core.Tmdb;
using Cinelo.ViewModels;

namespace Cinelo.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;

    public SettingsWindow(SettingsViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        ScreenFit.Apply(this);
        DataContext = viewModel;
        HiddenApiKey.Password = viewModel.TmdbKey.Value;
        viewModel.CloseRequested += (_, result) => DialogResult = result;
    }

    private void OnHiddenApiKeyChanged(object sender, RoutedEventArgs e) => _viewModel.TmdbKey.Value = HiddenApiKey.Password;

    private void OnCreateApiKeyClick(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(TmdbClient.ApiKeyPageUrl) { UseShellExecute = true })?.Dispose();

    private void OnApiKeyToggleClick(object sender, RoutedEventArgs e)
    {
        var show = HiddenApiKey.IsVisible;
        if (!show)
        {
            HiddenApiKey.Password = _viewModel.TmdbKey.Value;
        }

        HiddenApiKey.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        VisibleApiKey.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ApiKeyToggle.Content = show ? Strings.Settings_HideApiKey : Strings.Settings_ShowApiKey;
    }
}

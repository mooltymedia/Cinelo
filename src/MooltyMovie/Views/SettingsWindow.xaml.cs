using System.Windows;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        ScreenFit.Apply(this);
        DataContext = viewModel;
        viewModel.CloseRequested += (_, result) => DialogResult = result;
    }
}

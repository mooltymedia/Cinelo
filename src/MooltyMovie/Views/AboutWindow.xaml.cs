using System.Windows;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Views;

public partial class AboutWindow : Window
{
    public AboutWindow(AboutViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        ScreenFit.Apply(this);
        DataContext = viewModel;
        Loaded += (_, _) => viewModel.LoadCommand.Execute(null);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}

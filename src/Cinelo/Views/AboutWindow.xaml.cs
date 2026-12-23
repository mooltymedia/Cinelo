using System.Windows;
using Cinelo.ViewModels;

namespace Cinelo.Views;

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

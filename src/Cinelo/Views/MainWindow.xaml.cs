using System.Windows;
using Cinelo.ViewModels;

namespace Cinelo.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}

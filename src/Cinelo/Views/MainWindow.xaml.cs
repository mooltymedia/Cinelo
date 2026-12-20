using System.Windows;
using System.Windows.Input;
using Cinelo.ViewModels;

namespace Cinelo.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void OnLeftCardMouseEnter(object sender, MouseEventArgs e) => _viewModel.Duel.PreviewSide(DuelSide.Left);

    private void OnRightCardMouseEnter(object sender, MouseEventArgs e) => _viewModel.Duel.PreviewSide(DuelSide.Right);

    private void OnCardMouseLeave(object sender, MouseEventArgs e) => _viewModel.Duel.PreviewSide(null);
}

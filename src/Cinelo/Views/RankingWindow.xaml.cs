using System.Windows;
using System.Windows.Input;
using Cinelo.ViewModels;

namespace Cinelo.Views;

public partial class RankingWindow : Window
{
    public RankingWindow(RankingViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => viewModel.LoadCommand.Execute(null);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }
}

using System.Windows;
using Cinelo.ViewModels;

namespace Cinelo.Views;

public partial class ProfilesWindow : Window
{
    public ProfilesWindow(ProfilesViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        ScreenFit.Apply(this);
        DataContext = viewModel;
        viewModel.CloseRequested += (_, result) => DialogResult = result;
        Loaded += (_, _) => viewModel.LoadCommand.Execute(null);
    }
}

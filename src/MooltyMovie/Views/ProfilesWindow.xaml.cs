using System.Windows;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Views;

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

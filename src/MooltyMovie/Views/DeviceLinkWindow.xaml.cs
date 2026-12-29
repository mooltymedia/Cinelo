using System.ComponentModel;
using System.Windows;
using MooltyMovie.Core.Sync;

namespace MooltyMovie.Views;

public partial class DeviceLinkWindow : Window
{
    private readonly DeviceLinkViewModel _viewModel;

    public DeviceLinkWindow(DeviceLinkViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        InitializeComponent();
        ScreenFit.Apply(this);
        DataContext = viewModel;
        viewModel.PropertyChanged += OnViewModelChanged;
        Loaded += (_, _) => _ = viewModel.OpenAsync();
        Closed += OnClosed;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName != nameof(DeviceLinkViewModel.Page))
        {
            return;
        }

        if (_viewModel.Page == DeviceLinkPage.None)
        {
            Close();
        }
        else if (_viewModel.IsJoinPage)
        {
            Dispatcher.BeginInvoke(JoinCodeBox.Focus);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.PropertyChanged -= OnViewModelChanged;
        _viewModel.Close();
    }
}

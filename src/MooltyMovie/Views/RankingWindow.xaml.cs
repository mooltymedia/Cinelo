using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using MooltyMovie.ViewModels;

namespace MooltyMovie.Views;

public partial class RankingWindow : Window
{
    public RankingWindow(RankingViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        InitializeComponent();
        ScreenFit.Apply(this);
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

    private void OnRowMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement button || FindParent<ListBoxItem>(button) is not { ContextMenu: { } menu } item)
        {
            return;
        }

        var origin = button.TranslatePoint(new Point(0, button.ActualHeight), item);
        menu.PlacementTarget = item;
        menu.Placement = PlacementMode.Relative;
        menu.HorizontalOffset = origin.X;
        menu.VerticalOffset = origin.Y;
        menu.Closed += ResetPlacement;
        menu.IsOpen = true;

        static void ResetPlacement(object sender, RoutedEventArgs e)
        {
            var closed = (ContextMenu)sender;
            closed.Closed -= ResetPlacement;
            closed.Placement = PlacementMode.MousePoint;
            closed.HorizontalOffset = 0;
            closed.VerticalOffset = 0;
        }
    }

    private static T? FindParent<T>(DependencyObject child)
        where T : DependencyObject
    {
        var current = VisualTreeHelper.GetParent(child);
        while (current is not null and not T)
        {
            current = VisualTreeHelper.GetParent(current);
        }

        return current as T;
    }
}

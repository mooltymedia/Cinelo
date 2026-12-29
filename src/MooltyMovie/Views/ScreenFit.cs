using System.Windows;

namespace MooltyMovie.Views;

public static class ScreenFit
{
    public static void Apply(Window window) => Apply(window, SystemParameters.WorkArea.Size);

    public static void Apply(Window window, Size available)
    {
        ArgumentNullException.ThrowIfNull(window);

        window.MinWidth = Math.Min(window.MinWidth, available.Width);
        window.MinHeight = Math.Min(window.MinHeight, available.Height);
        window.Width = Math.Min(window.Width, available.Width);

        if (window.SizeToContent == SizeToContent.Height)
        {
            window.MaxHeight = available.Height;
        }
        else
        {
            window.Height = Math.Min(window.Height, available.Height);
        }
    }
}

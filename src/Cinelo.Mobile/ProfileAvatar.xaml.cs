using System.Globalization;
using Cinelo.Core.Profiles;

namespace Cinelo.Mobile;

public partial class ProfileAvatar : ContentView
{
    public ProfileAvatar()
    {
        InitializeComponent();
        Show(Profile.Default.Name, ProfileKind.General);
    }

    public void Show(string name, ProfileKind kind)
    {
        var trimmed = name.Trim();
        var isChild = kind == ProfileKind.Child;
        Initial.Text = trimmed.Length == 0 ? "?" : StringInfo.GetNextTextElement(trimmed).ToUpper(CultureInfo.CurrentCulture);
        Initial.TextColor = isChild ? Colors.White : Color.FromArgb("#2A1E00");
        Disc.Fill = new LinearGradientBrush(
            [
                new GradientStop(Color.FromArgb(isChild ? "#4DD0E1" : "#FFD978"), 0),
                new GradientStop(Color.FromArgb(isChild ? "#7C5CFF" : "#E5A00D"), 1),
            ],
            new Point(0, 0),
            new Point(1, 1));
        Ears.IsVisible = isChild;
        Disc.VerticalOptions = Initial.VerticalOptions = isChild ? LayoutOptions.End : LayoutOptions.Center;
    }
}

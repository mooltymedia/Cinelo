using System.Globalization;
using MooltyMovie.Core.Profiles;

namespace MooltyMovie.Mobile;

public partial class ProfileAvatar : ContentView
{
    public ProfileAvatar()
    {
        InitializeComponent();
        Show(Profile.Default.Name);
    }

    public void Show(string name)
    {
        var trimmed = name.Trim();
        Initial.Text = trimmed.Length == 0 ? "?" : StringInfo.GetNextTextElement(trimmed).ToUpper(CultureInfo.CurrentCulture);
    }
}

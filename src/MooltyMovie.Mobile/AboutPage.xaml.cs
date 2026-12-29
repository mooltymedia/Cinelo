using MooltyMovie.Core.Localization;

namespace MooltyMovie.Mobile;

public partial class AboutPage : ContentPage
{
    private const string IssuesAddress = "https://github.com/mooltymedia/MooltyMovie/issues";

    private const string TmdbAddress = "https://www.themoviedb.org";

    public AboutPage()
    {
        InitializeComponent();
        VersionLabel.Text = $"{Strings.About_Version} {AppInfo.Current.VersionString}";
    }

    private async void OnTmdbTapped(object? sender, TappedEventArgs e) => await OpenAsync(TmdbAddress);

    private async void OnContactClicked(object? sender, EventArgs e) => await OpenAsync(IssuesAddress);

    private async void OnPrivacyClicked(object? sender, EventArgs e) => await OpenAsync(MobileTexts.PrivacyAddress);

    private async Task OpenAsync(string address)
    {
        try
        {
            await Launcher.Default.OpenAsync(address);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(Strings.About_Title, TextFormat.Fill(Strings.Common_Error, exception.Message), Strings.Common_Close);
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e) => await Navigation.PopModalAsync();
}

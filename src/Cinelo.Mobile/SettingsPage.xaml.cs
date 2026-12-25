using Cinelo.Services;

namespace Cinelo.Mobile;

public partial class SettingsPage : ContentPage
{
    private readonly MobileSettings _settings;

    public SettingsPage(MobileSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        InitializeComponent();
        SoundsSwitch.IsToggled = settings.Sounds;
        StatsSwitch.IsToggled = settings.DuelStats;
    }

    private void OnSoundsTapped(object? sender, TappedEventArgs e) => SoundsSwitch.IsToggled = !SoundsSwitch.IsToggled;

    private void OnStatsTapped(object? sender, TappedEventArgs e) => StatsSwitch.IsToggled = !StatsSwitch.IsToggled;

    private void OnSoundsToggled(object? sender, ToggledEventArgs e)
    {
        if (_settings.Sounds != e.Value)
        {
            _settings.Sounds = e.Value;
        }
    }

    private void OnStatsToggled(object? sender, ToggledEventArgs e)
    {
        if (_settings.DuelStats != e.Value)
        {
            _settings.DuelStats = e.Value;
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e) => await Navigation.PopModalAsync();
}

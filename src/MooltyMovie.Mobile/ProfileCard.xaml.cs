using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Profiles;

namespace MooltyMovie.Mobile;

public partial class ProfileCard : ContentView
{
    private readonly Profile _profile;

    public ProfileCard(Profile profile, bool isCurrent)
    {
        ArgumentNullException.ThrowIfNull(profile);

        _profile = profile;
        InitializeComponent();
        Avatar.Show(profile.Name);
        NameLabel.Text = profile.Name;
        DetailsLabel.Text = profile.DuelCount == 0
            ? Strings.Profiles_NoDuel
            : TextFormat.Count(profile.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other);
        Box.Stroke = Color.FromArgb(isCurrent ? "#F5A623" : "#263A52");
        Box.BackgroundColor = Color.FromArgb(isCurrent ? "#2B2415" : "#142131");
        EditButton.AutomationId = $"EditProfile{profile.Id}";
    }

    public event EventHandler<Profile>? Selected;

    public event EventHandler<Profile>? EditRequested;

    public bool CanEdit
    {
        get => EditButton.IsVisible;
        set => EditButton.IsVisible = value;
    }

    private void OnTapped(object? sender, TappedEventArgs e) => Selected?.Invoke(this, _profile);

    private void OnEditTapped(object? sender, TappedEventArgs e) => EditRequested?.Invoke(this, _profile);
}

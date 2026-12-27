using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;

namespace Cinelo.Mobile;

public partial class ProfileCard : ContentView
{
    private readonly Profile _profile;

    public ProfileCard(Profile profile, bool isCurrent)
    {
        ArgumentNullException.ThrowIfNull(profile);

        _profile = profile;
        InitializeComponent();
        Avatar.Show(profile.Name, profile.Kind);
        NameLabel.Text = profile.Name;
        var duels = profile.DuelCount == 0
            ? Strings.Profiles_NoDuel
            : TextFormat.Count(profile.DuelCount, Strings.Count_Duels_One, Strings.Count_Duels_Other);
        DetailsLabel.Text = profile.Kind == ProfileKind.Child ? $"{Strings.Profiles_Child} · {duels}" : duels;
        Box.Stroke = Color.FromArgb(isCurrent ? "#E5A00D" : "#2A2A33");
        Box.BackgroundColor = Color.FromArgb(isCurrent ? "#221D14" : "#1A1A20");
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

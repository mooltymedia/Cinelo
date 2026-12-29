using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MooltyMovie.Core.Localization;

namespace MooltyMovie.Core.Sync;

public sealed record PlacementOption(string Label, string? SharedProfileId);

public sealed partial class ProfilePlacementViewModel : ObservableObject
{
    public ProfilePlacementViewModel(LocalProfile profile, IReadOnlyList<SharedProfile> sharedProfiles, PropertyChangedEventHandler onChanged)
    {
        ArgumentNullException.ThrowIfNull(profile);

        ProfileId = profile.Id;
        Title = TextFormat.Fill(Strings.Devices_ProfileWithDuels, profile.Name, CountDuels(profile.DuelCount));
        Options =
        [
            .. sharedProfiles.Select(shared => new PlacementOption(
                TextFormat.Fill(Strings.Devices_AddToProfile, shared.Name, CountDuels(shared.DuelCount)), shared.SyncId)),
            new PlacementOption(Strings.Devices_KeepApart, null),
        ];
        PropertyChanged += onChanged;
    }

    public long ProfileId { get; }

    public string Title { get; }

    public IReadOnlyList<PlacementOption> Options { get; }

    [ObservableProperty]
    public partial PlacementOption? Selected { get; set; }

    private static string CountDuels(int count) => TextFormat.Count(count, Strings.Count_Duels_One, Strings.Count_Duels_Other);
}

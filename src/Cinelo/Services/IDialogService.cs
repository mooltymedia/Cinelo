namespace Cinelo.Services;

public interface IDialogService
{
    bool ShowSettings();

    void ShowRanking();

    void ShowAbout();

    ProfilesDialogResult ShowProfiles();

    void ShowDeviceLink();

    Task RefreshOpenWindowsAsync();

    bool Confirm(string message);

    string? PickFolder(string title, string? initialDirectory);

    string? PickProfileFile();

    string? PickProfileDestination(string fileName);
}

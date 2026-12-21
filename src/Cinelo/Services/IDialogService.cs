namespace Cinelo.Services;

public interface IDialogService
{
    bool ShowSettings();

    void ShowRanking();

    void ShowAbout();

    bool ShowProfiles();

    bool Confirm(string message);

    string? PickFolder(string title, string? initialDirectory);
}

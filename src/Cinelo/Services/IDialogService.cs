namespace Cinelo.Services;

public interface IDialogService
{
    bool ShowSettings();

    void ShowRanking();

    void ShowAbout();

    string? PickFolder(string title, string? initialDirectory);
}

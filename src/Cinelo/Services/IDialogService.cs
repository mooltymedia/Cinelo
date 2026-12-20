namespace Cinelo.Services;

public interface IDialogService
{
    bool ShowSettings();

    void ShowRanking();

    string? PickFolder(string title, string? initialDirectory);
}

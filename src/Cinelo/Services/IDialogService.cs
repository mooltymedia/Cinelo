namespace Cinelo.Services;

public interface IDialogService
{
    bool ShowSettings();

    string? PickFolder(string title, string? initialDirectory);
}

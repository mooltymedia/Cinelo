using CommunityToolkit.Mvvm.ComponentModel;

namespace Cinelo.ViewModels;

public partial class MainViewModel : ObservableObject
{
    public MainViewModel()
    {
        StatusMessage = "Le squelette de Cinelo est prêt.";
    }

    [ObservableProperty]
    public partial string StatusMessage { get; set; }
}

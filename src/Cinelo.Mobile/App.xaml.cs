using Cinelo.Services;

namespace Cinelo.Mobile;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
        UserAppTheme = AppTheme.Dark;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_services.GetRequiredService<DuelPage>()) { Title = "Cinelo Mobile" };
#if WINDOWS
        window.Width = 412;
        window.Height = 860;
#endif
        window.Stopped += (_, _) =>
        {
            _services.GetRequiredService<ISoundPlayer>().StopAll();
            _ = _services.GetRequiredService<MobileBackup>().SaveAsync();
            _ = _services.GetRequiredService<MobileSync>().PauseAsync();
        };
        window.Resumed += (_, _) =>
        {
            _services.GetRequiredService<PosterUpdater>().Resume();
            _services.GetRequiredService<MobileSync>().Resume();
        };
        return window;
    }
}

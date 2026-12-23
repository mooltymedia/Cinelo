using System.Diagnostics;
using System.Windows;

namespace Cinelo.Services;

public sealed class AppRestarter : IAppRestarter
{
    private bool _isRequested;

    public void Restart()
    {
        _isRequested = true;
        Application.Current.Shutdown();
    }

    public void StartAgainIfRequested()
    {
        if (!_isRequested || Environment.ProcessPath is not { } path)
        {
            return;
        }

        Process.Start(new ProcessStartInfo(path, Environment.GetCommandLineArgs().Skip(1)))?.Dispose();
    }
}

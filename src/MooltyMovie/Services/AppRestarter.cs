using System.ComponentModel;
using System.Diagnostics;
using System.Windows;

namespace MooltyMovie.Services;

public sealed class AppRestarter : IAppRestarter
{
    private ProcessStartInfo? _next;

    private static ProcessStartInfo CurrentApplication =>
        new(Environment.ProcessPath!, Environment.GetCommandLineArgs().Skip(1));

    public void Restart() => CloseAndStart(CurrentApplication);

    public void CloseAndStart(ProcessStartInfo program)
    {
        _next = program;
        Application.Current.Shutdown();
    }

    public void StartNextIfRequested()
    {
        if (_next is null)
        {
            return;
        }

        try
        {
            Process.Start(_next)?.Dispose();
        }
        catch (Win32Exception)
        {
            Process.Start(CurrentApplication)?.Dispose();
        }
    }
}

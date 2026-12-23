using System.Diagnostics;

namespace Cinelo.Services;

public interface IAppRestarter
{
    void Restart();

    void CloseAndStart(ProcessStartInfo program);
}

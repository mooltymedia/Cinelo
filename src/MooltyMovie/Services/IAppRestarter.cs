using System.Diagnostics;

namespace MooltyMovie.Services;

public interface IAppRestarter
{
    void Restart();

    void CloseAndStart(ProcessStartInfo program);
}

using System.Diagnostics;
using MooltyMovie.Core.Updates;

namespace MooltyMovie.Services;

public interface IAppUpdater
{
    Task<AppUpdate?> FindAsync(CancellationToken cancellationToken);

    Task<ProcessStartInfo> PrepareAsync(AppUpdate update, IProgress<double> progress, CancellationToken cancellationToken);
}

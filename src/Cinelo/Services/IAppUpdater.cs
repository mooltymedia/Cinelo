using System.Diagnostics;
using Cinelo.Core.Updates;

namespace Cinelo.Services;

public interface IAppUpdater
{
    Task<AppUpdate?> FindAsync(CancellationToken cancellationToken);

    Task<ProcessStartInfo> PrepareAsync(AppUpdate update, IProgress<double> progress, CancellationToken cancellationToken);
}

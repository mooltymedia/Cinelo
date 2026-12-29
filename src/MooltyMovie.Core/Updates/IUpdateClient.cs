namespace MooltyMovie.Core.Updates;

public interface IUpdateClient
{
    Task<AppUpdate?> FindAsync(Version currentVersion, InstallationKind kind, CancellationToken cancellationToken = default);

    Task DownloadAsync(AppUpdate update, string filePath, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}

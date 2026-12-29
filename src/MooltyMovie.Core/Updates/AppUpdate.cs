namespace MooltyMovie.Core.Updates;

public sealed record AppUpdate(Version Version, InstallationKind Kind, long Size, string Sha256)
{
    public string FileName => Kind.FileName(Version);

    public Uri DownloadUri => new($"{UpdateClient.RepositoryUrl}/releases/download/v{Version}/{FileName}");

    public string PageUrl => $"{UpdateClient.RepositoryUrl}/releases/tag/v{Version}";
}

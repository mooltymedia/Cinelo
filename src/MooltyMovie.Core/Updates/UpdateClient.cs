using System.Net.Http.Json;
using System.Security.Cryptography;

namespace MooltyMovie.Core.Updates;

public sealed class UpdateClient(IHttpClientFactory httpClientFactory) : IUpdateClient
{
    public const string HttpClientName = "GitHub";

    public const string RepositoryUrl = "https://github.com/mooltymedia/MooltyMovie";

    public static readonly Uri LatestReleaseUri = new("https://api.github.com/repos/mooltymedia/MooltyMovie/releases/latest");

    private const string DigestPrefix = "sha256:";

    private static readonly Version LastVersionOfTheOldNumbering = new(4, 2, 1);

    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(30);

    public async Task<AppUpdate?> FindAsync(Version currentVersion, InstallationKind kind, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(currentVersion);

        var release = await httpClientFactory.CreateClient(HttpClientName)
            .GetFromJsonAsync(LatestReleaseUri, UpdateJsonContext.Default.ReleaseResponse, cancellationToken);

        if (release?.TagName is not { } tag
            || !Version.TryParse(tag.TrimStart('v'), out var version)
            || version <= currentVersion
            || version == LastVersionOfTheOldNumbering)
        {
            return null;
        }

        var fileName = kind.FileName(version);
        var asset = release.Assets?.FirstOrDefault(candidate => candidate.Name == fileName);

        return asset is { Size: > 0, Digest: { } digest } && digest.StartsWith(DigestPrefix, StringComparison.Ordinal)
            ? new AppUpdate(version, kind, asset.Size, digest[DigestPrefix.Length..])
            : null;
    }

    public async Task DownloadAsync(AppUpdate update, string filePath, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        try
        {
            await DownloadAndVerifyAsync(update, filePath, progress, cancellationToken);
        }
        catch
        {
            File.Delete(filePath);
            throw;
        }
    }

    private async Task DownloadAndVerifyAsync(AppUpdate update, string filePath, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        using var response = await httpClientFactory.CreateClient(HttpClientName)
            .GetAsync(update.DownloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using (var target = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var buffer = new byte[128 * 1024];
            long total = 0;
            int read;
            while ((read = await ReadAsync(source, buffer, cancellationToken)) > 0)
            {
                total += read;
                if (total > update.Size)
                {
                    throw new UpdateCorruptedException();
                }

                hash.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                progress?.Report((double)total / update.Size);
            }
        }

        if (!string.Equals(Convert.ToHexString(hash.GetHashAndReset()), update.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new UpdateCorruptedException();
        }
    }

    private static async Task<int> ReadAsync(Stream source, byte[] buffer, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ReadTimeout);

        try
        {
            return await source.ReadAsync(buffer, timeout.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException(exception.Message, exception);
        }
    }
}

using System.Net;
using System.Security.Cryptography;
using MooltyMovie.Core.Updates;

namespace MooltyMovie.Tests.Updates;

public sealed class UpdateClientTests : IDisposable
{
    private static readonly byte[] Content = [.. Enumerable.Range(0, 300_000).Select(value => (byte)value)];

    private static readonly string ContentHash = Convert.ToHexStringLower(SHA256.HashData(Content));

    private readonly string _filePath = Path.Combine(Path.GetTempPath(), $"mooltymovie-tests-{Guid.NewGuid():N}.zip");

    public void Dispose() => File.Delete(_filePath);

    [Theory]
    [InlineData(InstallationKind.Setup, "MooltyMovie-4.2.0-setup.exe", 3)]
    [InlineData(InstallationKind.PortableWithRuntime, "MooltyMovie-4.2.0-portable.zip", 2)]
    [InlineData(InstallationKind.PortableWithoutRuntime, "MooltyMovie-4.2.0-portable-no-dotnet.zip", 1)]
    public async Task FindAsync_WhenNewer_ReturnsTheFileOfTheInstallation(InstallationKind kind, string fileName, long size)
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(Release("v4.2.0", "sha256:abc")));

        var update = await CreateClient(handler).FindAsync(new Version(4, 1, 0), kind, TestContext.Current.CancellationToken);

        Assert.NotNull(update);
        Assert.Equal(new Version(4, 2, 0), update.Version);
        Assert.Equal(size, update.Size);
        Assert.Equal("abc", update.Sha256);
        Assert.Equal($"https://github.com/mooltymedia/MooltyMovie/releases/download/v4.2.0/{fileName}", update.DownloadUri.AbsoluteUri);
        Assert.Equal("https://github.com/mooltymedia/MooltyMovie/releases/tag/v4.2.0", update.PageUrl);
        Assert.Equal(UpdateClient.LatestReleaseUri, Assert.Single(handler.Requests).RequestUri);
    }

    [Theory]
    [InlineData("v4.1.0", "sha256:abc")]
    [InlineData("v4.0.9", "sha256:abc")]
    [InlineData("beta", "sha256:abc")]
    [InlineData("v4.2.0", "md5:abc")]
    public async Task FindAsync_WhenNotNewerOrNotVerifiable_ReturnsNothing(string tag, string digest)
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(Release(tag, digest)));

        Assert.Null(await CreateClient(handler).FindAsync(new Version(4, 1, 0), InstallationKind.Setup, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("v4.2.1", false)]
    [InlineData("v1.2.0", true)]
    public async Task FindAsync_FromTheNewNumbering_IgnoresTheLastOldRelease(string tag, bool isOffered)
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json(Release(tag, "sha256:abc")));

        var update = await CreateClient(handler).FindAsync(new Version(1, 1, 0), InstallationKind.Setup, TestContext.Current.CancellationToken);

        Assert.Equal(isOffered, update is not null);
    }

    [Fact]
    public async Task FindAsync_WhenTheFileIsMissing_ReturnsNothing()
    {
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Json("""{ "tag_name": "v4.2.0", "assets": [] }"""));

        Assert.Null(await CreateClient(handler).FindAsync(new Version(4, 1, 0), InstallationKind.Setup, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DownloadAsync_WritesTheVerifiedFile()
    {
        var progress = new ListProgress();

        await CreateClient(ContentHandler()).DownloadAsync(Update(Content.Length, ContentHash), _filePath, progress, TestContext.Current.CancellationToken);

        Assert.Equal(Content, await File.ReadAllBytesAsync(_filePath, TestContext.Current.CancellationToken));
        Assert.Equal(1, progress.Values[^1]);
    }

    [Theory]
    [InlineData(300_000, "00")]
    [InlineData(1_000, null)]
    public async Task DownloadAsync_WhenTheFileIsNotTheExpectedOne_DeletesIt(long size, string? hash)
    {
        await Assert.ThrowsAsync<UpdateCorruptedException>(() =>
            CreateClient(ContentHandler()).DownloadAsync(Update(size, hash ?? ContentHash), _filePath, null, TestContext.Current.CancellationToken));

        Assert.False(File.Exists(_filePath));
    }

    private static UpdateClient CreateClient(FakeHttpMessageHandler handler) => new(new FakeHttpClientFactory(handler));

    private static FakeHttpMessageHandler ContentHandler() =>
        new(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Content) });

    private static AppUpdate Update(long size, string hash) =>
        new(new Version(4, 2, 0), InstallationKind.PortableWithoutRuntime, size, hash);

    private static string Release(string tag, string digest)
    {
        var version = tag.TrimStart('v');
        return $$"""
            {
              "tag_name": "{{tag}}",
              "assets": [
                { "name": "MooltyMovie-{{version}}-portable-no-dotnet.zip", "size": 1, "digest": "{{digest}}" },
                { "name": "MooltyMovie-{{version}}-portable.zip", "size": 2, "digest": "{{digest}}" },
                { "name": "MooltyMovie-{{version}}-setup.exe", "size": 3, "digest": "{{digest}}" }
              ]
            }
            """;
    }

    private sealed class ListProgress : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }
}

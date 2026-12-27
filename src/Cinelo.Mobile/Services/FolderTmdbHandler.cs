#if DEBUG
using System.Net;

namespace Cinelo.Services;

public sealed class FolderTmdbHandler(string directory) : HttpMessageHandler
{
    public const string Variable = "Cinelo__TmdbDirectory";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(100, cancellationToken);
        var file = Path.Combine(directory, Path.GetFileName(request.RequestUri!.AbsolutePath));
        return File.Exists(file)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(await File.ReadAllBytesAsync(file, cancellationToken)) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
#endif

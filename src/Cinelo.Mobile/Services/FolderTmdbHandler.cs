#if DEBUG
using System.Net;
using System.Text;

namespace Cinelo.Services;

public sealed class FolderTmdbHandler(string directory) : HttpMessageHandler
{
    public const string Variable = "Cinelo__TmdbDirectory";

    private const string AcceptedKey = "demo";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(100, cancellationToken);
        var address = request.RequestUri!;
        if (address.Host == "image.tmdb.org")
        {
            var posters = Directory.GetFiles(directory, "*.jpg").Order(StringComparer.Ordinal).ToArray();
            var number = int.Parse(Path.GetFileNameWithoutExtension(address.AbsolutePath), System.Globalization.CultureInfo.InvariantCulture);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(await File.ReadAllBytesAsync(posters[number % posters.Length], cancellationToken)),
            };
        }

        if (!address.Query.Contains($"api_key={AcceptedKey}", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        var id = Path.GetFileName(address.AbsolutePath);
        var content = id == "authentication"
            ? "{}"
            : $$"""{"id":{{id}},"title":"Film {{id}}","release_date":"2000-01-01","runtime":100,"poster_path":"/{{id}}.jpg"}""";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
    }
}
#endif

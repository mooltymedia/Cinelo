using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MooltyMovie.Core.Players;

public sealed class HttpPlayersServer(HttpClient client) : IPlayersServer
{
    private static readonly Uri RankingAddress = new("v1/ranking", UriKind.Relative);

    public async Task<PlayersDownload?> ReadRankingAsync(string? knownTag, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, RankingAddress);
        if (knownTag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", knownTag);
        }

        using var response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotModified)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return new PlayersDownload(await response.Content.ReadAsByteArrayAsync(cancellationToken), response.Headers.ETag?.ToString());
    }

    public Task<PlayersSendResult> SaveAsync(
        PlayerIdentity player, long acceptedAt, IReadOnlyList<PlayerScore> movies, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(player);

        return SendAsync(
            HttpMethod.Put,
            $"v1/players/{player.Id}",
            player.Secret,
            JsonContent.Create(new PlayerScoresBody(acceptedAt, movies), PlayersJsonContext.Default.PlayerScoresBody),
            cancellationToken);
    }

    public Task<PlayersSendResult> WithdrawAsync(PlayerIdentity player, long withdrawnAt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(player);

        var path = string.Create(CultureInfo.InvariantCulture, $"v1/players/{player.Id}?at={withdrawnAt}");
        return SendAsync(HttpMethod.Delete, path, player.Secret, null, cancellationToken);
    }

    private async Task<PlayersSendResult> SendAsync(
        HttpMethod method, string path, string secret, HttpContent? content, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        using var response = await client.SendAsync(request, cancellationToken);
        return response.StatusCode switch
        {
            HttpStatusCode.Gone => PlayersSendResult.Withdrawn,
            _ when response.IsSuccessStatusCode => PlayersSendResult.Done,
            _ => PlayersSendResult.Failed,
        };
    }
}

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace MooltyMovie.Core.Sync;

public sealed class HttpSyncServer(HttpClient client) : ISyncServer
{
    public static Uri? ParseAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address) || !Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        var isSecure = uri.Scheme == Uri.UriSchemeHttps;
        var isLocal = uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
        if (!isSecure && !isLocal)
        {
            return null;
        }

        return uri.AbsoluteUri.EndsWith('/') ? uri : new Uri($"{uri.AbsoluteUri}/");
    }

    public async Task CreateGroupAsync(string groupId, string accessHash, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            HttpMethod.Post, "v1/groups", null, new CreateGroupBody(groupId, accessHash), SyncHttpJsonContext.Default.CreateGroupBody, cancellationToken);
        EnsureSuccess(response);
    }

    public async Task DeleteGroupAsync(string groupId, string accessToken, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"v1/groups/{groupId}", accessToken, cancellationToken);
        EnsureSuccess(response);
    }

    public async Task PushAsync(string groupId, string accessToken, string deviceId, IReadOnlyList<byte[]> payloads, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payloads);

        var body = new PushBody(deviceId, [.. payloads.Select(Convert.ToBase64String)]);
        using var response = await SendAsync(
            HttpMethod.Post, $"v1/groups/{groupId}/changes", accessToken, body, SyncHttpJsonContext.Default.PushBody, cancellationToken);
        EnsureSuccess(response);
    }

    public async Task<SyncPage> PullAsync(string groupId, string accessToken, string deviceId, long after, int waitSeconds, CancellationToken cancellationToken = default)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture, $"v1/groups/{groupId}/changes?after={after}&device={deviceId}&wait={waitSeconds}");
        using var response = await SendAsync(HttpMethod.Get, path, accessToken, cancellationToken);
        EnsureSuccess(response);

        var body = await ReadAsync(response, SyncHttpJsonContext.Default.PullBody, cancellationToken);
        return new SyncPage([.. body.Changes.Select(change => Decode(change.Payload))], body.Cursor, body.HasMore);
    }

    public async Task<TimeSpan> CreateInviteAsync(string groupId, string accessToken, string codeHash, byte[] publicKey, CancellationToken cancellationToken = default)
    {
        var body = new CreateInviteBody(codeHash, Convert.ToBase64String(publicKey));
        using var response = await SendAsync(
            HttpMethod.Post, $"v1/groups/{groupId}/invites", accessToken, body, SyncHttpJsonContext.Default.CreateInviteBody, cancellationToken);
        EnsureSuccess(response);

        return TimeSpan.FromSeconds((await ReadAsync(response, SyncHttpJsonContext.Default.InviteCreatedBody, cancellationToken)).ExpiresInSeconds);
    }

    public async Task<byte[]?> WaitForGuestAsync(string groupId, string accessToken, string codeHash, int waitSeconds, CancellationToken cancellationToken = default)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"v1/groups/{groupId}/invites/{codeHash}?wait={waitSeconds}");
        using var response = await SendAsync(HttpMethod.Get, path, accessToken, cancellationToken);
        EnsureSuccess(response);

        var key = (await ReadAsync(response, SyncHttpJsonContext.Default.KeyBody, cancellationToken)).PublicKey;
        return key is null ? null : Decode(key);
    }

    public async Task AnswerInviteAsync(string groupId, string accessToken, string codeHash, byte[] answer, CancellationToken cancellationToken = default)
    {
        var body = new PayloadBody(Convert.ToBase64String(answer));
        using var response = await SendAsync(
            HttpMethod.Put, $"v1/groups/{groupId}/invites/{codeHash}/answer", accessToken, body, SyncHttpJsonContext.Default.PayloadBody, cancellationToken);
        EnsureSuccess(response);
    }

    public async Task<byte[]?> JoinInviteAsync(string codeHash, byte[] publicKey, CancellationToken cancellationToken = default)
    {
        var body = new KeyBody(Convert.ToBase64String(publicKey));
        using var response = await SendAsync(
            HttpMethod.Post, $"v1/invites/{codeHash}/join", null, body, SyncHttpJsonContext.Default.KeyBody, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        EnsureSuccess(response);
        var key = (await ReadAsync(response, SyncHttpJsonContext.Default.KeyBody, cancellationToken)).PublicKey;
        return key is null ? null : Decode(key);
    }

    public async Task<byte[]?> WaitForAnswerAsync(string codeHash, int waitSeconds, CancellationToken cancellationToken = default)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"v1/invites/{codeHash}/answer?wait={waitSeconds}");
        using var response = await SendAsync(HttpMethod.Get, path, null, cancellationToken);
        EnsureSuccess(response);

        var payload = (await ReadAsync(response, SyncHttpJsonContext.Default.PayloadBody, cancellationToken)).Payload;
        return payload is null ? null : Decode(payload);
    }

    private static byte[] Decode(string value)
    {
        try
        {
            return Convert.FromBase64String(value);
        }
        catch (FormatException exception)
        {
            throw new SyncServerException(SyncFailure.Unexpected, exception.Message, exception);
        }
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var failure = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => SyncFailure.Refused,
            HttpStatusCode.NotFound or HttpStatusCode.Gone => SyncFailure.NotFound,
            HttpStatusCode.Conflict => SyncFailure.Conflict,
            HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable => SyncFailure.Busy,
            HttpStatusCode.InsufficientStorage => SyncFailure.Full,
            HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout => SyncFailure.Offline,
            _ => SyncFailure.Unexpected,
        };

        throw new SyncServerException(failure, $"The sync server answered {(int)response.StatusCode}.");
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync(typeInfo, cancellationToken)
                ?? throw new SyncServerException(SyncFailure.Unexpected, "The sync server sent an empty answer.");
        }
        catch (JsonException exception)
        {
            throw new SyncServerException(SyncFailure.Unexpected, exception.Message, exception);
        }
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? accessToken, CancellationToken cancellationToken) =>
        SendAsync(method, path, accessToken, null, cancellationToken);

    private Task<HttpResponseMessage> SendAsync<T>(
        HttpMethod method,
        string path,
        string? accessToken,
        T body,
        JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken) =>
        SendAsync(method, path, accessToken, JsonContent.Create(body, typeInfo), cancellationToken);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? accessToken, HttpContent? content, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = content };
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        try
        {
            return await client.SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw new SyncServerException(SyncFailure.Offline, exception.Message, exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SyncServerException(SyncFailure.Offline, exception.Message, exception);
        }
    }
}

internal sealed record CreateGroupBody(string GroupId, string AccessHash);

internal sealed record PushBody(string DeviceId, IReadOnlyList<string> Changes);

internal sealed record PullChange(long Seq, string Payload);

internal sealed record PullBody(IReadOnlyList<PullChange> Changes, long Cursor, bool HasMore);

internal sealed record KeyBody(string? PublicKey);

internal sealed record CreateInviteBody(string CodeHash, string PublicKey);

internal sealed record InviteCreatedBody(int ExpiresInSeconds);

internal sealed record PayloadBody(string? Payload);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(CreateGroupBody))]
[JsonSerializable(typeof(PushBody))]
[JsonSerializable(typeof(PullBody))]
[JsonSerializable(typeof(KeyBody))]
[JsonSerializable(typeof(CreateInviteBody))]
[JsonSerializable(typeof(InviteCreatedBody))]
[JsonSerializable(typeof(PayloadBody))]
internal sealed partial class SyncHttpJsonContext : JsonSerializerContext;

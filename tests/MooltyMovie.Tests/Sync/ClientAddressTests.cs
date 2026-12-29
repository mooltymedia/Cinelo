using System.Net;
using MooltyMovie.Core.Sync;
using MooltyMovie.Server;

namespace MooltyMovie.Tests.Sync;

public sealed class ClientAddressTests
{
    [Theory]
    [InlineData("172.64.10.20", "203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:172.64.10.20", "203.0.113.7", "203.0.113.7")]
    [InlineData("2606:4700::1", "2001:db8::5", "2001:db8::5")]
    [InlineData("172.64.10.20", null, "172.64.10.20")]
    [InlineData("172.64.10.20", "n'importe quoi", "172.64.10.20")]
    [InlineData("198.51.100.4", "203.0.113.7", "198.51.100.4")]
    [InlineData("192.168.1.10", "203.0.113.7", "192.168.1.10")]
    public void Resolve_TrustsTheHeaderOnlyFromCloudflare(string connection, string? header, string expected) =>
        Assert.Equal(IPAddress.Parse(expected), ClientAddress.Resolve(IPAddress.Parse(connection), header));

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:aaaa::1", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2:bbbb::9", "2001:db8:1:2::/64")]
    public void LimitKey_GroupsAnIpv6Connection(string address, string expected) =>
        Assert.Equal(expected, ClientAddress.LimitKey(IPAddress.Parse(address)));

    [Fact]
    public void LimitKey_WithoutAddress_IsLocal() => Assert.Equal("local", ClientAddress.LimitKey(null));

    [Fact]
    public async Task Server_BehindCloudflare_LimitsEachDeviceOnItsOwn()
    {
        await using var server = await LocalServer.StartAsync(("TrustProxy", "true"), ("JoinsPerMinute", "1"));

        Assert.NotEqual(HttpStatusCode.TooManyRequests, await TryCodeAsync(server, "172.64.10.20", "203.0.113.7"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await TryCodeAsync(server, "172.64.10.21", "203.0.113.7"));
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await TryCodeAsync(server, "172.64.10.20", "203.0.113.8"));
    }

    [Fact]
    public async Task Server_ForgedHeader_DoesNotEscapeTheLimit()
    {
        await using var server = await LocalServer.StartAsync(("TrustProxy", "true"), ("JoinsPerMinute", "1"));

        Assert.NotEqual(HttpStatusCode.TooManyRequests, await TryCodeAsync(server, "198.51.100.4", "203.0.113.7"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await TryCodeAsync(server, "198.51.100.4", "203.0.113.8"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await TryCodeAsync(server, "172.64.10.20, 198.51.100.4", "203.0.113.9"));
    }

    private static async Task<HttpStatusCode> TryCodeAsync(LocalServer server, string forwardedFor, string cloudflareClient)
    {
        var code = SyncCrypto.AccessHash(SyncCrypto.AccessToken(SyncCrypto.NewKey()));
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"v1/invites/{code}/answer", UriKind.Relative));
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add(ClientAddress.CloudflareHeader, cloudflareClient);
        using var response = await server.CreateHttpClient().SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }
}

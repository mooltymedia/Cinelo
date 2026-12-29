using System.Buffers.Text;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace MooltyMovie.Server;

internal static class ServerSetup
{
    private const int IdLength = 32;
    private const int MaxTokenLength = 100;
    private const string BearerPrefix = "Bearer ";

    public static string Version { get; } =
        typeof(ServerSetup).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0";

    public static void UseClientAddress(this WebApplication app)
    {
        var forwarded = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        };
        forwarded.KnownIPNetworks.Clear();
        forwarded.KnownProxies.Clear();
        app.UseForwardedHeaders(forwarded);
        app.Use((context, next) =>
        {
            context.Connection.RemoteIpAddress = ClientAddress.Resolve(
                context.Connection.RemoteIpAddress, context.Request.Headers[ClientAddress.CloudflareHeader]);
            return next(context);
        });
    }

    public static RateLimitPartition<string> Window(HttpContext context, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ClientAddress.LimitKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window });

    public static bool IsId(string? value) =>
        value is { Length: IdLength } && value.All(character => character is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    public static string? ReadToken(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith(BearerPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var token = header[BearerPrefix.Length..].Trim();
        return token.Length is 0 or > MaxTokenLength ? null : token;
    }

    public static string HashToken(string token) => Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static bool AreSame(string actual, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(actual), Encoding.UTF8.GetBytes(expected));
}

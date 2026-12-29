using System.Net;
using System.Net.Sockets;

namespace MooltyMovie.Server;

public static class ClientAddress
{
    public const string CloudflareHeader = "CF-Connecting-IP";

    private const int Ipv6GroupBits = 64;

    private static readonly IPNetwork[] CloudflareNetworks =
    [
        IPNetwork.Parse("173.245.48.0/20"),
        IPNetwork.Parse("103.21.244.0/22"),
        IPNetwork.Parse("103.22.200.0/22"),
        IPNetwork.Parse("103.31.4.0/22"),
        IPNetwork.Parse("141.101.64.0/18"),
        IPNetwork.Parse("108.162.192.0/18"),
        IPNetwork.Parse("190.93.240.0/20"),
        IPNetwork.Parse("188.114.96.0/20"),
        IPNetwork.Parse("197.234.240.0/22"),
        IPNetwork.Parse("198.41.128.0/17"),
        IPNetwork.Parse("162.158.0.0/15"),
        IPNetwork.Parse("104.16.0.0/13"),
        IPNetwork.Parse("104.24.0.0/14"),
        IPNetwork.Parse("172.64.0.0/13"),
        IPNetwork.Parse("131.0.72.0/22"),
        IPNetwork.Parse("2400:cb00::/32"),
        IPNetwork.Parse("2606:4700::/32"),
        IPNetwork.Parse("2803:f800::/32"),
        IPNetwork.Parse("2405:b500::/32"),
        IPNetwork.Parse("2405:8100::/32"),
        IPNetwork.Parse("2a06:98c0::/29"),
        IPNetwork.Parse("2c0f:f248::/32"),
    ];

    public static IPAddress? Resolve(IPAddress? connection, string? cloudflareHeader)
    {
        var address = Simplify(connection);
        return address is not null
            && Array.Exists(CloudflareNetworks, network => network.Contains(address))
            && IPAddress.TryParse(cloudflareHeader, out var client)
                ? Simplify(client)
                : address;
    }

    public static string LimitKey(IPAddress? address)
    {
        var client = Simplify(address);
        if (client is null)
        {
            return "local";
        }

        if (client.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return client.ToString();
        }

        var bytes = client.GetAddressBytes();
        Array.Clear(bytes, Ipv6GroupBits / 8, bytes.Length - (Ipv6GroupBits / 8));
        return $"{new IPAddress(bytes)}/{Ipv6GroupBits}";
    }

    private static IPAddress? Simplify(IPAddress? address) =>
        address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address;
}

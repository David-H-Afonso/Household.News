using System.Net;
using System.Net.Sockets;

namespace Household.News;

internal static class PublicFeedHttp
{
    public const string Client = "public-subscriptions";

    private static readonly IPNetwork[] Reserved4 = new[]
    {
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16",
        "172.16.0.0/12", "192.0.0.0/24", "192.0.2.0/24", "192.88.99.0/24", "192.168.0.0/16",
        "198.18.0.0/15", "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/3",
    }.Select(IPNetwork.Parse).ToArray();
    private static readonly IPNetwork Global6 = IPNetwork.Parse("2000::/3");
    private static readonly IPNetwork[] Reserved6 = new[] { "2001::/23", "2001:db8::/32", "2002::/16", "3fff::/20" }
        .Select(IPNetwork.Parse).ToArray();

    public static Uri? Address(string? input, Uri? origin = null)
    {
        if (input is not { Length: > 0 and <= 2048 } || input.Any(char.IsControl)) return null;
        var parsed = origin is null ? Uri.TryCreate(input, UriKind.Absolute, out var uri) : Uri.TryCreate(origin, input, out uri);
        if (!parsed || uri is null || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            uri.Fragment.Length != 0 || !PublicName(uri)) return null;
        return uri;
    }

    private static bool PublicName(Uri uri)
    {
        var host = uri.IdnHost;
        return uri.HostNameType == UriHostNameType.Dns && host.Contains('.') && !host.EndsWith('.') &&
            !new[] { ".local", ".localhost", ".internal", ".invalid", ".test", ".onion", ".home.arpa" }
                .Any(suffix => host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
    }

    private static bool PublicIp(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.AddressFamily == AddressFamily.InterNetwork
            ? !Reserved4.Any(range => range.Contains(address))
            : Global6.Contains(address) && !Reserved6.Any(range => range.Contains(address));
    }

    public static SocketsHttpHandler Handler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        AutomaticDecompression = DecompressionMethods.All,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        ConnectCallback = Connect,
    };

    public static async Task<HttpResponseMessage> Get(HttpClient client, HttpRequestMessage request, CancellationToken token)
    {
        var uri = Address(request.RequestUri?.AbsoluteUri) ?? throw new HttpRequestException("Public HTTPS required.");
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        for (var hop = 0; hop < 3 && (int)response.StatusCode is 301 or 302 or 303 or 307 or 308; hop++)
        {
            var next = Address(response.Headers.Location?.OriginalString, uri);
            response.Dispose();
            if (next is null) throw new HttpRequestException("Unsupported publisher redirect.");
            uri = next;
            using var redirect = new HttpRequestMessage(HttpMethod.Get, uri);
            response = await client.SendAsync(redirect, HttpCompletionOption.ResponseHeadersRead, token);
        }
        return response;
    }

    private static async ValueTask<Stream> Connect(SocketsHttpConnectionContext context, CancellationToken token)
    {
        if (context.DnsEndPoint.Port != 443 || Address(context.InitialRequestMessage.RequestUri?.AbsoluteUri) is null)
            throw new HttpRequestException("Public HTTPS required.");
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token);
        // Check the whole answer, then connect to the checked address without a second resolution.
        if (addresses.Length == 0 || addresses.Any(address => !PublicIp(address)))
            throw new HttpRequestException("The publisher resolved to a non-public network.");
        foreach (var address in addresses.OrderBy(address => address.AddressFamily == AddressFamily.InterNetwork ? 0 : 1))
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, 443), token);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException) { socket.Dispose(); }
            catch { socket.Dispose(); throw; }
        }
        throw new HttpRequestException("Could not reach the publisher.");
    }
}

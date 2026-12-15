using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace Household.News;

public sealed record PhoneBoxSettings(Guid OwnerId, string WebhookUrl, string WebhookToken, string CertificateSha256)
{
    public static PhoneBoxSettings? Load(IConfiguration config)
    {
        var path = config["News:PhoneBoxConfigPath"];
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length is 0 or > 8192) return null;
            var data = JsonSerializer.Deserialize<PhoneBoxSettings>(File.ReadAllBytes(path), new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return data is not null && Valid(data) ? data : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { return null; }
    }

    private static bool Valid(PhoneBoxSettings data)
    {
        if (data.OwnerId == Guid.Empty || data.WebhookToken is not { Length: >= 32 and <= 512 }
            || !data.WebhookToken.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '~' or '+' or '/' or '=')
            || data.CertificateSha256 is not { Length: 64 } || !data.CertificateSha256.All(Uri.IsHexDigit)
            || !Uri.TryCreate(data.WebhookUrl, UriKind.Absolute, out var url) || url.Scheme != "https"
            || url.UserInfo.Length != 0 || url.Query.Length != 0 || url.Fragment.Length != 0
            || url.AbsolutePath != "/api/push/household-news" || !IPAddress.TryParse(url.Host, out var ip)) return false;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        var bytes = ip.GetAddressBytes();
        return bytes.Length == 4 && (bytes[0] == 10 || bytes[0] == 192 && bytes[1] == 168
            || bytes[0] == 172 && bytes[1] is >= 16 and <= 31);
    }
}

public static class PhoneBoxBridge
{
    public const int Limit = 72;

    public static IReadOnlyList<Article> Latest(NewsStore store, Guid owner)
    {
        var first = store.List(owner, EditionName.Main, false, null);
        var next = first.Next is null ? [] : store.List(owner, EditionName.Main, false, first.Next).Items;
        return first.Items.Concat(next).Take(Limit).ToArray();
    }

    public static int Slot(string articleId) => (int)(BinaryPrimitives.ReadUInt32BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(articleId))) & 0x0fffffff);

    public static object Snapshot(NewsStore store, Guid owner)
    {
        var articles = Latest(store, owner);
        var duplicates = articles.GroupBy(article => Slot(article.Id)).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        var sources = store.Sources(owner).Where(source => source.Edition == EditionName.Main).ToArray();
        return new
        {
            schema = 2,
            checkedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            errors = sources.Count(source => source.Error is not null),
            items = articles.Select(article => new
            {
                slot = Slot(article.Id),
                article.Title,
                source = article.Kind == "steam" ? "steam" : article.SourceId,
                sourceName = article.Source,
                published = article.PublishedAt is long time ? time * 1000 : 0,
                read = article.ReadAt is not null,
                openable = !duplicates.Contains(Slot(article.Id)) && SafeLink(article.Url) is not null,
            }).ToArray(),
        };
    }

    public static string? Open(NewsStore store, Guid owner, int slot)
    {
        if (slot is < 0 or > 0x0fffffff) return null;
        var matches = Latest(store, owner).Where(article => Slot(article.Id) == slot).ToArray();
        if (matches.Length != 1 || SafeLink(matches[0].Url) is not string link) return null;
        return store.RecordOpen(owner, matches[0].Id) is null ? null : link;
    }

    private static string? SafeLink(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")
            || uri.UserInfo.Length != 0 || !uri.IsDefaultPort || uri.HostNameType != UriHostNameType.Dns
            || uri.IsLoopback) return null;
        var host = uri.IdnHost.TrimEnd('.');
        if (!host.Contains('.') || IPAddress.TryParse(host, out _) || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) return null;
        return uri.AbsoluteUri;
    }
}

public sealed class PhoneBoxPublisher(NewsStore store, IConfiguration config, ILogger<PhoneBoxPublisher> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = PhoneBoxSettings.Load(config);
        if (settings is null)
        {
            if (!string.IsNullOrWhiteSpace(config["News:PhoneBoxConfigPath"]))
                log.LogWarning("PhoneBox no está habilitado: configuración ausente o inválida.");
            return;
        }
        var pin = Convert.FromHexString(settings.CertificateSha256);
        using var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            ServerCertificateCustomValidationCallback = (_, certificate, _, _) => IsPinned(certificate, pin),
        };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        var unavailable = false;
        do
        {
            try
            {
                var payload = JsonSerializer.SerializeToUtf8Bytes(PhoneBoxBridge.Snapshot(store, settings.OwnerId),
                    new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (payload.Length > 60 * 1024) throw new InvalidOperationException("PhoneBox payload too large.");
                using var request = new HttpRequestMessage(HttpMethod.Post, settings.WebhookUrl + "?ttl=180")
                {
                    Content = new ByteArrayContent(payload),
                };
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.WebhookToken);
                using var result = await client.SendAsync(request, stoppingToken);
                result.EnsureSuccessStatusCode();
                if (unavailable) log.LogInformation("Noticias ha recuperado la conexión con PhoneBox.");
                unavailable = false;
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested && error is
                HttpRequestException or IOException or InvalidOperationException or OperationCanceledException or Microsoft.Data.Sqlite.SqliteException)
            {
                if (!unavailable) log.LogWarning("No se pudo entregar Noticias a PhoneBox ({FailureType}).", error.GetType().Name);
                unavailable = true;
            }
            await Task.Delay(TimeSpan.FromSeconds(unavailable ? 60 : 15), stoppingToken);
        } while (!stoppingToken.IsCancellationRequested);
    }

    private static bool IsPinned(X509Certificate2? certificate, byte[] expected)
    {
        if (certificate is null) return false;
        var now = DateTime.UtcNow;
        return now >= certificate.NotBefore.ToUniversalTime() && now <= certificate.NotAfter.ToUniversalTime()
            && CryptographicOperations.FixedTimeEquals(SHA256.HashData(certificate.RawData), expected);
    }
}

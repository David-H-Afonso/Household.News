using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace Household.News;

public sealed record FeedResult(IReadOnlyList<Article> Items, string? ETag, string? LastModified);
public sealed class SourceLimited(long waitSeconds) : Exception("La fuente ha limitado las consultas.")
{
    public long WaitSeconds { get; } = waitSeconds;
}

public sealed class FeedReader(HttpClient http)
{
    private const int MaxBytes = 2 * 1024 * 1024;

    public async Task<FeedResult> Read(NewsSource source, PollState previous, CancellationToken token)
    {
        var url = source.Kind == "steam"
            ? $"https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid={source.AppId}&count=2&maxlength=1&feeds=steam_community_announcements"
            : source.Url!;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (previous.ETag is not null) request.Headers.TryAddWithoutValidation("If-None-Match", previous.ETag);
        if (previous.LastModified is not null) request.Headers.TryAddWithoutValidation("If-Modified-Since", previous.LastModified);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        if (response.StatusCode == HttpStatusCode.NotModified)
            return new FeedResult([], previous.ETag, previous.LastModified);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var retry = response.Headers.RetryAfter;
            var seconds = (retry?.Delta ?? (retry?.Date - DateTimeOffset.UtcNow))?.TotalSeconds;
            throw new SourceLimited((long)Math.Max(900, seconds ?? 900));
        }
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength > MaxBytes) throw new InvalidDataException("Respuesta demasiado grande.");
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var buffer = new MemoryStream();
        var block = new byte[16384];
        int size;
        while ((size = await stream.ReadAsync(block, timeout.Token)) > 0)
        {
            if (buffer.Length + size > MaxBytes) throw new InvalidDataException("Respuesta demasiado grande.");
            buffer.Write(block, 0, size);
        }
        buffer.Position = 0;
        var items = source.Kind == "steam" ? ReadSteam(buffer, source) : ReadXml(buffer, source);
        return new FeedResult(items, response.Headers.ETag?.ToString(), response.Content.Headers.LastModified?.ToString("R"));
    }

    internal static IReadOnlyList<Article> ReadXml(Stream stream, NewsSource source)
    {
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxBytes
        });
        var root = XDocument.Load(reader).Root ?? throw new InvalidDataException("RSS vacío.");
        var atom = root.Name.LocalName == "feed";
        if (!atom && root.Name.LocalName != "rss") throw new InvalidDataException("Formato RSS/Atom no reconocido.");
        var container = atom ? root : Child(root, "channel") ?? throw new InvalidDataException("Canal RSS ausente.");
        var result = new Dictionary<string, Article>();
        foreach (var row in container.Elements().Where(item => item.Name.LocalName == (atom ? "entry" : "item")).Take(50))
        {
            var link = atom
                ? row.Elements().FirstOrDefault(element => element.Name.LocalName == "link"
                    && (string?)element.Attribute("rel") is null or "alternate")?.Attribute("href")?.Value
                : Child(row, "link")?.Value;
            if (!Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")
                || uri.UserInfo.Length != 0 || uri.AbsoluteUri.Length > 2048) continue;
            var title = CleanTitle(Child(row, "title")?.Value);
            if (title.Length == 0) continue;
            var key = Child(row, atom ? "id" : "guid")?.Value.Trim();
            var date = atom ? Child(row, "published") ?? Child(row, "updated") : Child(row, "pubDate");
            var time = DateTimeOffset.TryParse(date?.Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var stamp)
                ? stamp.ToUnixTimeSeconds() : (long?)null;
            var id = Id(source.Id, string.IsNullOrEmpty(key) ? uri.AbsoluteUri : key);
            result.TryAdd(id, new Article(id, source.Id, source.Name, source.Kind, title, uri.AbsoluteUri, time, null));
        }
        return result.Values.ToArray();
    }

    private static IReadOnlyList<Article> ReadSteam(Stream stream, NewsSource source)
    {
        using var json = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 32 });
        var news = json.RootElement.GetProperty("appnews");
        if (news.GetProperty("appid").GetInt32() != source.AppId)
            throw new InvalidDataException("Steam devolvió un juego distinto.");
        var result = new Dictionary<string, Article>();
        foreach (var row in news.GetProperty("newsitems").EnumerateArray().Take(2))
        {
            if (row.GetProperty("feedname").GetString() != "steam_community_announcements") continue;
            var gid = row.GetProperty("gid").GetString();
            if (string.IsNullOrEmpty(gid) || gid.Length > 24 || !gid.All(char.IsAsciiDigit)) continue;
            var title = CleanTitle(row.GetProperty("title").GetString());
            if (title.Length == 0) continue;
            var date = row.TryGetProperty("date", out var raw) && raw.TryGetInt64(out var number) && number > 0 ? number : (long?)null;
            var id = Id(source.Id, gid);
            result.TryAdd(id, new Article(id, source.Id, source.Name, source.Kind, title,
                "https://store.steampowered.com/news/externalpost/steam_community_announcements/" + gid, date, null));
        }
        return result.Values.ToArray();
    }

    private static XElement? Child(XElement element, string name) => element.Elements().FirstOrDefault(part => part.Name.LocalName == name);
    private static string CleanTitle(string? title)
    {
        var result = string.Join(' ', WebUtility.HtmlDecode(title ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return result.Length > 240 ? result[..240] : result;
    }
    private static string Id(string source, string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source + "\n" + key)));
}

internal static class RssOutput
{
    public static string Build(IReadOnlyList<Article> items, string origin)
    {
        var channel = new XElement("channel", new XElement("title", "Noticias · Household"), new XElement("link", origin),
            new XElement("description", "Titulares recientes de RSS y Steam."));
        foreach (var article in items)
        {
            var row = new XElement("item", new XElement("title", article.Title), new XElement("link", article.Url),
                new XElement("guid", new XAttribute("isPermaLink", false), article.Id), new XElement("category", article.Source));
            if (article.PublishedAt is long time && time is >= -62135596800 and <= 253402300799)
                row.Add(new XElement("pubDate", DateTimeOffset.FromUnixTimeSeconds(time).ToString("R", CultureInfo.InvariantCulture)));
            channel.Add(row);
        }
        return new XDocument(new XElement("rss", new XAttribute("version", "2.0"), channel)).ToString(SaveOptions.DisableFormatting);
    }
}

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Household.News;

public sealed record FeedResult(IReadOnlyList<Article> Items, string? ETag, string? LastModified);
public sealed class SourceLimited(long waitSeconds) : Exception("La fuente ha limitado las consultas.")
{
    public long WaitSeconds { get; } = waitSeconds;
}

public sealed class FeedReader(HttpClient http, NewsStore store, IHttpClientFactory? clients = null)
{
    internal const int MaxBytes = 2 * 1024 * 1024;
    private static readonly XNamespace Media = "http://search.yahoo.com/mrss/";
    private static readonly HashSet<string> RssImageHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "assetsio.gnwcdn.com", "www.eurogamer.es", "www.gamingonlinux.com", "i.blogs.es", "cdn.factorio.com",
        "webcdn.factorio.com", "www.factorio.com", "wow.zamimg.com", "www.gematsu.com", "www.muylinux.com",
        "www.nintenderos.com", "i.ytimg.com",
        "imagenes.elpais.com", "img.europapress.es", "static.eldiario.es", "imagenes.20minutos.es", "e00-elmundo.uecdn.es",
        "www.abc.es", "static.abc.es", "fitgirl-repacks.site",
        "clan.fastly.steamstatic.com",
        "media.vandal.net", "videos.vandalimg.com", "nintendoeverything.com", "www.dsogaming.com",
        "www.anaitgames.com", "www.videogameschronicle.com", "images.digitalfoundry.net",
        "eu-images.contentstack.com", "automaton-media.com", "insider-gaming.com",
        "cdn.mos.cms.futurecdn.net", "assets.rpgsite.net", "images.rpgsite.net",
        "images.nintendolife.com", "gaming-cdn.com", "hardzone.es",
    };
    private static readonly HashSet<string> SteamImageHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "clan.cloudflare.steamstatic.com", "clan.fastly.steamstatic.com", "cdn.cloudflare.steamstatic.com",
        "shared.cloudflare.steamstatic.com", "cdn.akamai.steamstatic.com", "shared.fastly.steamstatic.com", "shared.steamstatic.com",
    };
    private static readonly Regex HtmlImage = new("<img\\b[^>]*?\\s(?:src|data-src)\\s*=\\s*(?:\"([^\"]+)\"|'([^']+)')",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex SteamImage = new(@"\[img\]([^\[]+)\[/img\]", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    private readonly PublisherImages _publishers = new(http);
    private readonly ConcurrentDictionary<string, long> _coverRetryAfter = new(StringComparer.Ordinal);

    public async Task<FeedResult> Read(NewsSource source, PollState previous, CancellationToken token)
    {
        var url = source.Kind == "steam"
            ? $"https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid={source.AppId}&count=2&maxlength=3000&feeds=steam_community_announcements"
            : source.Url!;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (previous.ETag is not null) request.Headers.TryAddWithoutValidation("If-None-Match", previous.ETag);
        if (previous.LastModified is not null) request.Headers.TryAddWithoutValidation("If-Modified-Since", previous.LastModified);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var personal = source.Personal ? clients!.CreateClient(PublicFeedHttp.Client) : null;
        using var response = personal is null ? await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
            : await PublicFeedHttp.Get(personal, request, timeout.Token);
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
        if (source.Id == NintenderosImages.SourceId && source.Kind == "rss")
            items = await AddNintendoCovers(items, cancellationToken: token);
        else if (source.Kind == "rss")
            items = await AddPublisherCovers(items, source, personal, token);
        return new FeedResult(items, response.Headers.ETag?.ToString(), response.Content.Headers.LastModified?.ToString("R"));
    }

    internal Task<string?> NintendoCover(string address, CancellationToken token) =>
        _publishers.Cover(NintenderosImages.SourceId, new Uri("https://www.nintenderos.com/feed/"), address, token);

    private async Task<IReadOnlyList<Article>> AddPublisherCovers(IReadOnlyList<Article> items, NewsSource source,
        HttpClient? personal, CancellationToken token)
    {
        var result = items.ToArray();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(7));
        try
        {
            await Parallel.ForEachAsync(
                Enumerable.Range(0, result.Length).Where(i => result[i].ImageUrl is null).Take(4),
                new ParallelOptions { CancellationToken = budget.Token, MaxDegreeOfParallelism = 2 },
                async (i, stop) =>
                {
                    var item = result[i];
                    var image = store.ExistingCover(item.Id) ?? (personal is null
                        ? await _publishers.Cover(item.SourceId, new Uri(source.Url!), item.Url, stop)
                        : await new PublisherImages(personal).PersonalCover(item.Url, new Uri(source.Url!), stop));
                    if (image is not null) result[i] = item with { ImageUrl = image };
                });
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        return result;
    }

    internal async Task FillPublisherArchive(Catalog catalog, CancellationToken token)
    {
        var publishers = catalog.Sources
            .Where(source => source.Kind == "rss" && source.Edition == EditionName.Main
                && source.Id != NintenderosImages.SourceId && source.Url is not null
                && Uri.TryCreate(source.Url, UriKind.Absolute, out _))
            .GroupBy(source => source.Id)
            .ToDictionary(group => group.Key, group => group.First());
        if (publishers.Count == 0) return;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var candidates = store.PublisherCoverCandidates(publishers.Keys, 50)
            .Where(item => !_coverRetryAfter.TryGetValue(item.Id, out var retry) || retry <= now)
            .ToArray();
        await Parallel.ForEachAsync(candidates, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 2 },
            async (item, stop) =>
            {
                var source = publishers[item.SourceId];
                string? image = null;
                try
                {
                    image = await _publishers.Cover(source.Id, new Uri(source.Url!), item.Url, stop);
                }
                catch (Exception error) when (!stop.IsCancellationRequested && error is HttpRequestException or IOException or OperationCanceledException or UriFormatException) { }
                if (image is not null && PublicFeedHttp.Address(image) is { } verified)
                {
                    store.SetPublisherCover(item.Id, item.SourceId, verified.AbsoluteUri);
                    _coverRetryAfter.TryRemove(item.Id, out _);
                }
                else if (!stop.IsCancellationRequested)
                    _coverRetryAfter[item.Id] = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 3600;
            });
    }

    private async Task<IReadOnlyList<Article>> AddNintendoCovers(IReadOnlyList<Article> items, CancellationToken cancellationToken)
    {
        var covers = store.NintendoCovers();
        var result = items.Select(item => covers.TryGetValue(item.Id, out var cover) ? item with { ImageUrl = cover } : item).ToArray();
        // Only look up the newest missing covers. Keep the RSS thumbnail if the publisher page does not answer.
        var missing = result.Where(item => !NintenderosImages.IsCover(item.ImageUrl)).Take(12).ToArray();
        var newCovers = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            await Parallel.ForEachAsync(missing, new ParallelOptions { CancellationToken = budget.Token, MaxDegreeOfParallelism = 2 },
                async (item, stop) =>
                {
                    if (await NintendoCover(item.Url, stop) is string cover)
                        newCovers[item.Id] = cover;
                });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
        return result.Select(item => newCovers.TryGetValue(item.Id, out var cover) ? item with { ImageUrl = cover } : item).ToArray();
    }

    internal async Task FillNintendoArchive(CancellationToken token)
    {
        var missing = store.NintendoCoverCandidates();
        await Parallel.ForEachAsync(missing, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 2 },
            async (item, stop) =>
            {
                if (await NintendoCover(item.Url, stop) is string cover) store.SetNintendoCover(item.Id, cover);
            });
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
        var feedUri = new Uri(source.Url!);
        foreach (var row in container.Elements().Where(item => item.Name.LocalName == (atom ? "entry" : "item")))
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
            result.TryAdd(id, new Article(id, source.Id, source.Name, source.Kind, title, uri.AbsoluteUri, time, RssImage(row, feedUri, source.Personal)));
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
            var contents = row.TryGetProperty("contents", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
            var image = SteamImage.Matches(contents ?? "").Select(match => SafeImage(
                match.Groups[1].Value.Replace("{STEAM_CLAN_IMAGE}", "https://clan.cloudflare.steamstatic.com/images", StringComparison.Ordinal),
                null, SteamImageHosts)).FirstOrDefault(uri => uri is not null);
            result.TryAdd(id, new Article(id, source.Id, source.Name, source.Kind, title,
                "https://store.steampowered.com/news/externalpost/steam_community_announcements/" + gid, date, image));
        }
        return result.Values.ToArray();
    }

    private static string? RssImage(XElement row, Uri feed, bool personal)
    {
        var attachments = row.Elements().SelectMany(child => child.Name == Media + "group" ? child.Elements() : [child])
            .OrderBy(item => item.Name == Media + "thumbnail"); // Prefer the full-size image over a thumbnail.
        foreach (var attachment in attachments)
        {
            var type = (string?)attachment.Attribute("type");
            var imageType = type?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true;
            var typeSaysImage = imageType || (string?)attachment.Attribute("medium") == "image";
            var candidate = attachment switch
            {
                { Name: var name } when name == Media + "thumbnail" || name == Media + "content" && (typeSaysImage || type is null)
                    => (string?)attachment.Attribute("url"),
                { Name.LocalName: "enclosure" } when imageType => (string?)attachment.Attribute("url"),
                { Name.LocalName: "link" } when (string?)attachment.Attribute("rel") == "enclosure" && imageType
                    => (string?)attachment.Attribute("href"),
                _ => null,
            };
            if (CoverAddress(candidate, feed, personal) is string image) return image;
        }

        foreach (var snippet in row.Elements().Where(node => node.Name.LocalName is "description" or "encoded" or "summary" or "content"))
        {
            foreach (Match match in HtmlImage.Matches(snippet.Value))
            {
                var location = match.Groups[match.Groups[1].Success ? 1 : 2].Value;
                if (CoverAddress(location, feed, personal) is string image) return image;
            }
        }
        return null;
    }

    private static string? CoverAddress(string? raw, Uri feed, bool personal) => personal
        ? PublicFeedHttp.Address(WebUtility.HtmlDecode(raw)?.Trim(), feed)?.AbsoluteUri
        : SafeImage(raw, feed, RssImageHosts);

    internal static string? SafeImage(string? raw, Uri? baseUri, HashSet<string> hosts)
    {
        var value = WebUtility.HtmlDecode(raw)?.Trim();
        if (value is not { Length: > 0 and <= 2048 }) return null;
        var parsed = baseUri is null ? Uri.TryCreate(value, UriKind.Absolute, out var uri) : Uri.TryCreate(baseUri, value, out uri);
        if (!parsed || uri is null)
            return null;
        return uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 && hosts.Contains(uri.Host)
            ? uri.AbsoluteUri : null;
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
    public static string Build(IReadOnlyList<Article> items, string origin, string edition)
    {
        var spanish = edition == EditionName.Spain;
        var channel = new XElement("channel", new XElement("title", spanish ? "Actualidad española · Household" : "Noticias · Household"),
            new XElement("link", spanish ? origin + (origin.Contains('?') ? "&" : "?") + "edicion=espana" : origin),
            new XElement("description", spanish ? "Titulares de política y actualidad española." : "Titulares recientes de RSS y Steam."));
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

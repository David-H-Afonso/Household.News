using System.Text;
using System.Text.RegularExpressions;

namespace Household.News;

internal static class NintenderosImages
{
    public const string SourceId = "nintenderos";
    private const string Host = "www.nintenderos.com";
    public static bool IsCover(string? address) => FeedReader.SafeImage(address, null, [Host]) is string image
        && new Uri(image).AbsolutePath.StartsWith("/wp-content/uploads/", StringComparison.Ordinal);
}

internal sealed class PublisherImages(HttpClient http)
{
    // Exact publisher hosts, keyed by trusted catalog ID. Article links cannot expand the allowlist.
    private static readonly Dictionary<string, string> Publishers = new(StringComparer.Ordinal)
    {
        [NintenderosImages.SourceId] = "www.nintenderos.com",
        ["dsogaming"] = "www.dsogaming.com",
        ["anaitgames"] = "www.anaitgames.com",
        ["insider-gaming"] = "insider-gaming.com",
        ["nintendo-everything"] = "nintendoeverything.com",
    };
    private const int HeadLimit = 128 * 1024;
    private static readonly Regex MetaTag = new(@"<meta\b[^>]+>", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    private static readonly Regex MetaAttribute = new("""
        \s(?<name>property|content)\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)')
        """, RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);

    public static bool Supports(string source) => Publishers.ContainsKey(source);

    public async Task<string?> Cover(string source, string address, CancellationToken token)
    {
        if (!Publishers.TryGetValue(source, out var host) || FeedReader.SafeImage(address, null, [host]) is not string safe)
            return null;
        return await Cover(new Uri(safe), candidate =>
            FeedReader.SafeImage(candidate, new Uri(safe), [host]) is string image &&
            (source != NintenderosImages.SourceId || NintenderosImages.IsCover(image)) ? image : null, token);
    }

    public async Task<string?> PersonalCover(string address, Uri publisher, CancellationToken token)
    {
        if (PublicFeedHttp.Address(address) is not { } page || page.IdnHost != publisher.IdnHost) return null;
        return await Cover(page, candidate =>
            PublicFeedHttp.Address(System.Net.WebUtility.HtmlDecode(candidate)?.Trim(), page)?.AbsoluteUri, token);
    }

    private async Task<string?> Cover(Uri page, Func<string?, string?> accept, CancellationToken token)
    {
        if (page.AbsolutePath == "/" || page.AbsolutePath.StartsWith("/wp-", StringComparison.Ordinal)) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var response = await http.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "text/html") return null;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var head = new char[HeadLimit];
            var length = 0;
            while (length < head.Length)
            {
                var read = await reader.ReadAsync(head.AsMemory(length, Math.Min(4096, head.Length - length)), timeout.Token);
                if (read == 0) break;
                var tail = head.AsSpan(Math.Max(0, length - 7), read + Math.Min(length, 7));
                length += read;
                if (tail.IndexOf("</head>", StringComparison.OrdinalIgnoreCase) >= 0) break;
            }
            return FromHead(new string(head, 0, length), accept);
        }
        catch (Exception error) when (!token.IsCancellationRequested && error is HttpRequestException or IOException or OperationCanceledException)
        {
            return null;
        }
    }

    private static string? FromHead(string markup, Func<string?, string?> accept)
    {
        var end = markup.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (end >= 0) markup = markup[..end];
        foreach (Match tag in MetaTag.Matches(markup))
        {
            string? property = null, content = null;
            foreach (Match attribute in MetaAttribute.Matches(tag.Value))
            {
                var value = attribute.Groups["value"].Value;
                if (attribute.Groups["name"].Value.Equals("property", StringComparison.OrdinalIgnoreCase)) property = value;
                else content = value;
            }
            if (!string.Equals(property, "og:image", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(property, "og:image:secure_url", StringComparison.OrdinalIgnoreCase)) continue;
            if (accept(content) is string image) return image;
        }
        return null;
    }

}

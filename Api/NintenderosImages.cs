using System.Text;
using System.Text.RegularExpressions;

namespace Household.News;

internal sealed class NintenderosImages(HttpClient http)
{
    public const string SourceId = "nintenderos";
    private const string Host = "www.nintenderos.com";
    private const int HeadLimit = 128 * 1024;
    private static readonly Regex MetaTag = new(@"<meta\b[^>]+>", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    private static readonly Regex MetaAttribute = new("""
        \s(?<name>property|content)\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)')
        """, RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);

    public static bool IsCover(string? address) => PublisherUrl(address, out var url)
        && url.AbsolutePath.StartsWith("/wp-content/uploads/", StringComparison.Ordinal);

    public async Task<string?> Cover(string address, CancellationToken token)
    {
        if (!PublisherUrl(address, out var page) || page.AbsolutePath.StartsWith("/wp-", StringComparison.Ordinal)) return null;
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
            return FromHead(new string(head, 0, length), page);
        }
        catch (Exception error) when (!token.IsCancellationRequested && error is HttpRequestException or IOException or OperationCanceledException)
        {
            return null;
        }
    }

    internal static string? FromHead(string markup, Uri page)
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
            if (FeedReader.SafeImage(content, page, [Host]) is string image && IsCover(image)) return image;
        }
        return null;
    }

    private static bool PublisherUrl(string? address, out Uri url)
    {
        if (Uri.TryCreate(address, UriKind.Absolute, out var candidate) && candidate.Scheme == "https"
            && candidate.IsDefaultPort && candidate.UserInfo.Length == 0 && candidate.Host == Host)
        {
            url = candidate;
            return true;
        }
        url = null!;
        return false;
    }
}

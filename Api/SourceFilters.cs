using System.Globalization;
using System.Text;

namespace Household.News;

public sealed record FeedMetadata(string[] Categories, string Url);

public static class SourceFilter
{
    public static bool Allows(NewsSource source, FeedMetadata metadata)
    {
        var filters = source.Filters;
        if (filters is null) return true;

        var excluded = AnyMatch(filters.CategoriesExcluded ?? [], metadata.Categories)
            || AnySegment(filters.UrlSegmentsExcluded ?? [], metadata.Url);
        if (excluded) return false;

        var allowedCategories = filters.CategoriesAllowed is { Length: > 0 };
        var allowedSegments = filters.UrlSegmentsAllowed is { Length: > 0 };
        if (!allowedCategories && !allowedSegments) return true;

        return (!allowedCategories || AnyMatch(filters.CategoriesAllowed!, metadata.Categories))
            && (!allowedSegments || AnySegment(filters.UrlSegmentsAllowed!, metadata.Url));
    }

    private static bool AnyMatch(string[] patterns, string[] values)
    {
        foreach (var pattern in patterns)
        {
            var normalizedPattern = Normalize(pattern);
            if (normalizedPattern.Length == 0) continue;
            if (values.Any(value => Normalize(value) == normalizedPattern)) return true;
        }
        return false;
    }

    private static bool AnySegment(string[] patterns, string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Normalize).ToArray();
        foreach (var pattern in patterns)
        {
            var normalized = Normalize(pattern).Trim('/');
            if (normalized.Length > 0 && segments.Any(segment => segment == normalized)) return true;
        }
        return false;
    }

    public static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            var unicode = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (unicode != UnicodeCategory.NonSpacingMark) builder.Append(ch);
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}

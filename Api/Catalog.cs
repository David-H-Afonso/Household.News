using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Household.News;

public sealed record SourceFilters(string[]? CategoriesAllowed = null, string[]? CategoriesExcluded = null,
    string[]? UrlSegmentsAllowed = null, string[]? UrlSegmentsExcluded = null);

public sealed record NewsSource(string Id, string Kind, string Name, string? Url, int? AppId,
    string Edition = EditionName.Main, bool Personal = false, SourceFilters? Filters = null);

public static class EditionName
{
    public const string Main = "portada";
    public const string Spain = "espana";

    public static bool Valid(string? edition) => edition is Main or Spain;
}

public sealed record Catalog(IReadOnlyList<NewsSource> Sources, bool Collect, string Sha256)
{
    // The catalog uses known public providers. Adding a
    // provider is a configuration and code review, not a way to make arbitrary requests.
    private static readonly HashSet<string> RssHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "www.eurogamer.es", "www.gamingonlinux.com", "www.factorio.com", "www.muylinux.com",
        "www.nintenderos.com", "www.xataka.com", "www.wowhead.com", "www.gematsu.com", "fitgirl-repacks.site",
        "feeds.elpais.com", "www.europapress.es", "www.eldiario.es", "www.20minutos.es", "e00-elmundo.uecdn.es", "www.abc.es",
        "store.steampowered.com",
        "www.vidaextra.com", "www.anaitgames.com", "www.3djuegos.com", "www.gamesindustry.biz",
        "www.videogameschronicle.com", "www.dsogaming.com", "www.digitalfoundry.net", "www.gamedeveloper.com",
        "automaton-media.com", "insider-gaming.com", "www.pcgamer.com", "www.rpgsite.net",
        "www.eurogamer.net", "www.rockpapershotgun.com", "www.nintendolife.com", "nintendoeverything.com",
        "news.instant-gaming.com", "vandal.elespanol.com", "hardzone.es"
    };

    public static Catalog Load(IConfiguration config)
    {
        var path = config["News:CatalogPath"] ?? Path.Combine(AppContext.BaseDirectory, "sources.json");
        var content = File.ReadAllBytes(path);
        ReadOnlySpan<byte> json = content.AsSpan();
        if (json.StartsWith(new byte[] { 0xef, 0xbb, 0xbf })) json = json[3..];
        var sources = JsonSerializer.Deserialize<NewsSource[]>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Falta la selección de fuentes.");

        if (sources.Length is 0 or > 350 || sources.Any(source => source is null)
            || sources.Select(source => source.Id).Distinct().Count() != sources.Length)
            throw new InvalidOperationException("La selección de fuentes está vacía, es demasiado grande o tiene identificadores repetidos.");

        foreach (var source in sources)
        {
            if (source is null || source.Personal || string.IsNullOrWhiteSpace(source.Id)
                || source.Id.StartsWith("rss-personal-", StringComparison.Ordinal) || !Regex.IsMatch(source.Id, "^[a-z0-9-]{1,60}$")
                || string.IsNullOrWhiteSpace(source.Name) || source.Name.Length > 120 || !EditionName.Valid(source.Edition) || !Valid(source))
                throw new InvalidOperationException("Hay una fuente fuera de la configuración admitida.");
        }

        if (sources.Where(source => source.Kind == "steam").GroupBy(source => source.AppId).Any(group => group.Count() > 1))
            throw new InvalidOperationException("La selección contiene AppID repetidos.");

        return new Catalog(sources, config.GetValue("News:Collect", true), Convert.ToHexStringLower(SHA256.HashData(content)));
    }

    private static bool Valid(NewsSource source) => source.Kind switch
    {
        "rss" => source.AppId is null && Uri.TryCreate(source.Url, UriKind.Absolute, out var uri)
            && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 && RssHosts.Contains(uri.Host),
        "steam" => source.Url is null && source.AppId is > 0 && source.Edition == EditionName.Main,
        _ => false,
    };
}

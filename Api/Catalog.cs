using System.Text.Json;
using System.Text.RegularExpressions;

namespace Household.News;

public sealed record NewsSource(string Id, string Kind, string Name, string? Url, int? AppId);

public sealed record Catalog(IReadOnlyList<NewsSource> Sources, bool Collect)
{
    // The pilot is limited to the public providers already used by the panel. Adding a
    // provider is a configuration and code review, not a way to make arbitrary requests.
    private static readonly HashSet<string> RssHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "www.eurogamer.es", "www.gamingonlinux.com", "www.factorio.com", "www.muylinux.com",
        "www.nintenderos.com", "www.xataka.com", "www.wowhead.com", "www.gematsu.com"
    };

    public static Catalog Load(IConfiguration config)
    {
        var path = config["News:CatalogPath"] ?? Path.Combine(AppContext.BaseDirectory, "sources.json");
        var sources = JsonSerializer.Deserialize<NewsSource[]>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Falta la selección de fuentes.");

        if (sources.Length is 0 or > 350 || sources.Any(source => source is null)
            || sources.Select(source => source.Id).Distinct().Count() != sources.Length)
            throw new InvalidOperationException("La selección de fuentes está vacía, es demasiado grande o tiene identificadores repetidos.");

        foreach (var source in sources)
        {
            if (source is null || string.IsNullOrWhiteSpace(source.Id) || !Regex.IsMatch(source.Id, "^[a-z0-9-]{1,60}$")
                || string.IsNullOrWhiteSpace(source.Name) || source.Name.Length > 120 || !Valid(source))
                throw new InvalidOperationException("Hay una fuente fuera de la configuración admitida.");
        }

        if (sources.Where(source => source.Kind == "steam").GroupBy(source => source.AppId).Any(group => group.Count() > 1))
            throw new InvalidOperationException("La selección contiene AppID repetidos.");

        return new Catalog(sources, config.GetValue("News:Collect", true));
    }

    private static bool Valid(NewsSource source) => source.Kind switch
    {
        "rss" => source.AppId is null && Uri.TryCreate(source.Url, UriKind.Absolute, out var uri)
            && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 && RssHosts.Contains(uri.Host),
        "steam" => source.Url is null && source.AppId is > 0,
        _ => false,
    };
}

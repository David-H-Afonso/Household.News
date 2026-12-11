using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Household.News;

internal sealed class SteamCovers(Catalog catalog, IHttpClientFactory clients, ILogger<SteamCovers> log)
    : BackgroundService
{
    private const int BatchSize = 40;
    private const string StoreBrowse = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=";
    private const string AssetRoot = "https://shared.akamai.steamstatic.com/store_item_assets/";
    private static readonly Regex ArtworkFile = new(
        @"\A(?:[a-f0-9]{40}/)?(?:header|capsule_616x353|library_hero)(?:_alt_assets_[0-9]+)?\.jpg\z", RegexOptions.NonBacktracking);
    private sealed record Artwork(string? Cover, string? Hero);
    private readonly ConcurrentDictionary<int, Artwork> _covers = new();
    private readonly Dictionary<string, int> _appIds = catalog.Sources
        .Where(source => source.Kind == "steam" && source.AppId is > 0)
        .ToDictionary(source => source.Id, source => source.AppId!.Value);

    public ArticlePage WithCovers(ArticlePage page) => page with
    {
        Items = page.Items.Select(item => _appIds.TryGetValue(item.SourceId, out var appId)
            && _covers.TryGetValue(appId, out var artwork)
                ? item with { CoverUrl = artwork.Cover, HeroUrl = artwork.Hero }
                : item).ToArray(),
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!catalog.Collect || _appIds.Count == 0) return;
        var batches = _appIds.Values.Distinct().Chunk(BatchSize).ToArray();
        using var http = clients.CreateClient(nameof(SteamCovers));
        while (!stoppingToken.IsCancellationRequested)
        {
            var interval = TimeSpan.FromDays(1);
            try
            {
                foreach (var batch in batches)
                {
                    if (batch != batches[0]) await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                    await LoadBatch(http, batch, stoppingToken);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested &&
                exception is HttpRequestException or JsonException or OperationCanceledException)
            {
                log.LogWarning("No se pudieron actualizar las portadas de Steam ({Type}).", exception.GetType().Name);
                interval = TimeSpan.FromMinutes(30);
            }
            await Task.Delay(interval, stoppingToken);
        }
    }

    private async Task LoadBatch(HttpClient http, int[] appIds, CancellationToken token)
    {
        var input = JsonSerializer.Serialize(new
        {
            ids = appIds.Select(appId => new { appid = appId }),
            context = new { language = "spanish", country_code = "ES" },
            data_request = new { include_assets = true },
        });
        using var response = await http.GetAsync(StoreBrowse + Uri.EscapeDataString(input), token);
        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        if (payload.RootElement.ValueKind != JsonValueKind.Object
            || !payload.RootElement.TryGetProperty("response", out var result) || result.ValueKind != JsonValueKind.Object
            || !result.TryGetProperty("store_items", out var items) || items.ValueKind != JsonValueKind.Array)
            throw new JsonException("Invalid Steam store items response.");

        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("appid", out var id)
                || id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var appId) || !appIds.Contains(appId)
                || !item.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Object) continue;

            var query = assets.TryGetProperty("last_modified", out var version) && version.ValueKind == JsonValueKind.Number
                && version.TryGetInt64(out var stamp) && stamp > 0 ? $"?t={stamp}" : "";
            var cover = AssetUrl(assets, "main_capsule", appId, query) ?? AssetUrl(assets, "header", appId, query);
            var hero = AssetUrl(assets, "library_hero", appId, query);
            if (cover is not null || hero is not null) _covers[appId] = new Artwork(cover, hero);
        }
    }

    private static string? AssetUrl(JsonElement assets, string key, int appId, string query) =>
        assets.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is string file && ArtworkFile.IsMatch(file)
            ? $"{AssetRoot}steam/apps/{appId}/{file}{query}"
            : null;
}

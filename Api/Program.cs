using System.Net;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;
using Household.News;

if (args is ["healthcheck" or "catalog-check"])
{
    using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(3) };
    var checkCatalog = args[0] == "catalog-check";
    try
    {
        using var response = await client.GetAsync("http://127.0.0.1:8080" + (checkCatalog ? "/internal/catalog-sha256" : "/healthz"));
        if (!response.IsSuccessStatusCode) return 1;
        if (checkCatalog) Console.WriteLine(await response.Content.ReadAsStringAsync());
        return 0;
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException) { return 1; }
}

if (args is ["import-rss", var sourceId, var file])
{
    var config = WebApplication.CreateBuilder([]).Configuration;
    var source = Catalog.Load(config).Sources.SingleOrDefault(item => item.Id == sourceId && item.Kind == "rss");
    if (source is null) throw new InvalidOperationException("La fuente no figura como RSS en el catálogo.");
    using var stream = File.OpenRead(file);
    if (stream.Length > FeedReader.MaxBytes) throw new InvalidDataException("RSS fuera del límite de 2 MiB.");
    var articles = FeedReader.ReadXml(stream, source);
    SQLitePCL.Batteries_V2.Init();
    var target = new NewsStore(config["News:DatabasePath"] ?? "data/news.db");
    Console.WriteLine($"Importadas {target.ImportSnapshot(source.Id, articles)} de {articles.Count} entradas de {source.Id}.");
    return 0;
}

if (args is ["phonebox-open", var slotText])
{
    if (!int.TryParse(slotText, out var slot)) return 2;
    var config = WebApplication.CreateBuilder([]).Configuration;
    var settings = PhoneBoxSettings.Load(config);
    if (settings is null) return 2;
    SQLitePCL.Batteries_V2.Init();
    var news = new NewsStore(config["News:DatabasePath"] ?? "data/news.db");
    var link = PhoneBoxBridge.Open(news, settings.OwnerId, slot);
    if (link is null) return 2;
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { url = link }));
    return 0;
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 8192);
_ = HouseholdSession.SessionEndpoint(builder.Configuration["News:HouseholdSessionUrl"]);
builder.Services.AddSingleton(Catalog.Load(builder.Configuration));
builder.Services.AddSingleton(new NewsStore(builder.Configuration["News:DatabasePath"] ?? "data/news.db"));
builder.Services.AddSingleton<ReaderProfiles>();
builder.Services.AddSingleton<ReaderBackups>();
builder.Services.AddSingleton<PersonalArtwork>();
builder.Services.AddSingleton<NewsRanking>();
builder.Services.AddHttpClient(PublicFeedHttp.Client, http =>
{
    http.Timeout = TimeSpan.FromSeconds(15);
    http.DefaultRequestHeaders.UserAgent.ParseAdd("Household.News/1.0");
}).ConfigurePrimaryHttpMessageHandler(PublicFeedHttp.Handler);
builder.Services.AddHttpClient<FeedReader>(http =>
{
    http.Timeout = TimeSpan.FromSeconds(15);
    http.DefaultRequestHeaders.UserAgent.ParseAdd("Household.News/1.0");
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    UseCookies = false,
    AutomaticDecompression = System.Net.DecompressionMethods.All,
});
builder.Services.AddHttpClient(nameof(SteamCovers), http =>
{
    http.Timeout = TimeSpan.FromSeconds(8);
    http.MaxResponseContentBufferSize = 512 * 1024;
    http.DefaultRequestHeaders.UserAgent.ParseAdd("Household.News/1.0");
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    UseCookies = false,
    AutomaticDecompression = DecompressionMethods.All,
});
builder.Services.AddSingleton<SteamCovers>();
builder.Services.AddHostedService(services => services.GetRequiredService<SteamCovers>());
builder.Services.AddHttpClient<HouseholdSession>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
    client.MaxResponseContentBufferSize = 16384;
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    UseCookies = false,
    UseProxy = false,
    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
});
builder.Services.AddSingleton<Collector>();
builder.Services.AddHostedService(services => services.GetRequiredService<Collector>());
builder.Services.AddHostedService<PhoneBoxPublisher>();

var app = builder.Build();
SQLitePCL.Batteries_V2.Init();
var store = app.Services.GetRequiredService<NewsStore>();
var legacyReader = builder.Configuration["News:LegacyReaderUserId"];
if (!string.IsNullOrEmpty(legacyReader) && (!Guid.TryParse(legacyReader, out var legacyId) || legacyId == Guid.Empty))
    throw new InvalidOperationException("News:LegacyReaderUserId debe ser un ID de usuario de Household.");
store.Initialize(app.Services.GetRequiredService<Catalog>().Sources, string.IsNullOrEmpty(legacyReader) ? null : Guid.Parse(legacyReader));
var publicUrl = builder.Configuration["News:PublicUrl"];
if (!string.IsNullOrWhiteSpace(publicUrl) && (!Uri.TryCreate(publicUrl, UriKind.Absolute, out var configuredUrl)
    || configuredUrl.Scheme is not ("http" or "https") || configuredUrl.UserInfo.Length != 0))
    throw new InvalidOperationException("News:PublicUrl debe ser una URL HTTP o HTTPS.");

app.Use(async (http, next) =>
{
    http.Response.Headers.CacheControl = "no-store";
    await next(http);
});
app.MapGet("/healthz", (NewsStore news) => news.Check() ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503));
// Used by the operator inside the collector container; the web serves no /internal routes.
app.MapGet("/internal/catalog-sha256", (HttpContext http, Catalog catalog) =>
    IsLoopback(http.Connection.RemoteIpAddress) ? Results.Text(catalog.Sha256) : Results.NotFound());
var reader = app.MapGroup("").AddEndpointFilter((context, next) =>
    context.HttpContext.RequestServices.GetRequiredService<HouseholdSession>().Require(context, next));
reader.MapGet("/api/sources", (HttpContext http, NewsStore news) => news.Sources(HouseholdSession.UserId(http)));
reader.MapGet("/api/directory/{id}/preview", (string id, HttpContext http, NewsStore news) =>
    id.Length <= 60 ? Results.Ok(new { article = news.CachedPreview(HouseholdSession.UserId(http), id) }) : Results.BadRequest());
reader.MapGet("/api/articles/{id}/artwork", (string id, HttpContext http, PersonalArtwork artwork) =>
    IsArticleId(id) ? artwork.Get(HouseholdSession.UserId(http), id, http.RequestAborted)
        : Task.FromResult<IResult>(Results.BadRequest()));
reader.MapGet("/api/profiles/{kind}", (string kind, HttpContext http, ReaderProfiles profiles) =>
    kind is "games" or "sources" ? Results.Ok(profiles.Export(HouseholdSession.UserId(http), kind)) : Results.NotFound());
reader.MapPut("/api/profiles/games", (GameProfile profile, HttpContext http, ReaderProfiles profiles) =>
    SaveProfile(http, () => profiles.Save(HouseholdSession.UserId(http), profile)));
reader.MapPut("/api/profiles/sources", (SourceProfile profile, HttpContext http, ReaderProfiles profiles) =>
    SaveProfile(http, () => profiles.Save(HouseholdSession.UserId(http), profile)));
reader.MapPut("/api/subscriptions", (SubscriptionChange change, HttpContext http, ReaderProfiles profiles) =>
    SaveProfile(http, () => profiles.Subscribe(HouseholdSession.UserId(http), change.SourceIds)));
reader.MapPut("/api/personal-feeds", (PersonalFeed feed, HttpContext http, ReaderProfiles profiles) =>
    SaveProfile(http, () => profiles.AddFeed(HouseholdSession.UserId(http), feed)));
reader.MapGet("/api/backup", (HttpContext http, ReaderBackups backups) =>
    Results.Ok(backups.Export(HouseholdSession.UserId(http))));
reader.MapPut("/api/backup", (BackupChunk chunk, HttpContext http, ReaderBackups backups) =>
    http.Request.Headers["X-Noticias-Client"] != "1" ? Results.StatusCode(403)
        : backups.Import(HouseholdSession.UserId(http), chunk));
reader.MapGet("/api/articles/{id}/state", (string id, HttpContext http, NewsStore news) =>
    IsArticleId(id) ? Save(news.GetState(HouseholdSession.UserId(http), id)) : Results.BadRequest());
reader.MapPut("/api/refresh", (string? edition, HttpContext http, Collector collector) =>
{
    if (http.Request.Headers["X-Noticias-Client"] != "1") return Results.StatusCode(403);
    edition ??= EditionName.Main;
    if (!EditionName.Valid(edition)) return Results.BadRequest();
    var sources = collector.RequestRefresh(HouseholdSession.UserId(http), edition);
    var queued = sources.Count > 0;
    return Results.Json(new { queued, sources }, statusCode: queued ? 202 : 200);
});
reader.MapGet("/api/articles", (bool? unread, string? before, string? edition, bool? includeDismissed,
    string? order, string? section, HttpContext http, NewsStore news, SteamCovers covers, NewsRanking ranking, ReaderProfiles profiles) =>
{
    edition ??= EditionName.Main;
    if (!EditionName.Valid(edition) || order is not (null or "recent" or "personal") || section is { Length: > 48 })
        return Results.BadRequest();
    var user = HouseholdSession.UserId(http);
    if (order == "personal" && edition == EditionName.Main && (before is null || !IsArticleId(before)))
    {
        var ranked = ranking.List(user, unread == true, includeDismissed == true, before, section);
        return ranked is null ? Results.StatusCode(410) : Results.Ok(covers.WithCovers(ranked));
    }
    if (before is not null && !IsArticleId(before)) return Results.BadRequest();
    var sectionSources = section is null ? null : profiles.SectionSources(user, section);
    return Results.Ok(covers.WithCovers(news.List(user, edition, unread == true, before, includeDismissed == true, sectionSources: sectionSources)));
});
reader.MapGet("/rss.xml", (string? edition, HttpContext http, NewsStore news) =>
{
    edition ??= EditionName.Main;
    if (!EditionName.Valid(edition)) return Results.BadRequest();
    var home = string.IsNullOrWhiteSpace(publicUrl) ? http.Request.Scheme + "://" + http.Request.Host + "/noticias" : publicUrl;
    return Results.Text(RssOutput.Build(news.List(HouseholdSession.UserId(http), edition, false, null).Items, home, edition),
        "application/rss+xml; charset=utf-8");
});

var feedback = reader.MapGroup("/api/articles/{id}").AddEndpointFilter((context, next) =>
{
    var http = context.HttpContext;
    if (http.Request.Headers["X-Noticias-Client"] != "1") return ValueTask.FromResult<object?>(Results.StatusCode(403));
    return http.Request.RouteValues["id"] is string id && IsArticleId(id)
        ? next(context) : ValueTask.FromResult<object?>(Results.BadRequest());
});
feedback.MapPut("/reading", (string id, ReadingChange change, HttpContext http, NewsStore news) =>
    change.Read is bool value ? Save(news.SetRead(HouseholdSession.UserId(http), id, value)) : Results.BadRequest());
feedback.MapPut("/opened", (string id, HttpContext http, NewsStore news) =>
    Save(news.RecordOpen(HouseholdSession.UserId(http), id)));
feedback.MapPut("/saved", (string id, SavedChange change, HttpContext http, NewsStore news) =>
    change.Saved is bool value ? Save(news.SetSaved(HouseholdSession.UserId(http), id, value)) : Results.BadRequest());
feedback.MapPut("/interest", (string id, InterestChange change, HttpContext http, NewsStore news) =>
    change.Interest is null or "interested" or "not-interested"
        ? Save(news.SetInterest(HouseholdSession.UserId(http), id, change.Interest)) : Results.BadRequest());
feedback.MapPut("/interest-reasons", (string id, InterestReasonsChange change, HttpContext http, NewsStore news) =>
{
    if (change.Reasons is not { } reasons || !ReaderBackups.ValidReasons(reasons, change.Other) ||
        !ReaderBackups.ValidText(change.Other, 500))
        return Results.BadRequest();
    var state = news.SetReasons(HouseholdSession.UserId(http), id, reasons.Distinct().ToArray(),
        string.IsNullOrWhiteSpace(change.Other) ? null : change.Other);
    return state is null ? Results.Conflict() : Results.Ok(state);
});
feedback.MapPut("/note", (string id, NoteChange change, HttpContext http, NewsStore news) =>
{
    if (!ReaderBackups.ValidText(change.Note, 1000))
        return Results.BadRequest();
    return Save(news.SetNote(HouseholdSession.UserId(http), id, string.IsNullOrWhiteSpace(change.Note) ? null : change.Note.Trim()));
});

app.Run();
return 0;

static bool IsArticleId(string id) => id.Length == 64 && Regex.IsMatch(id, "^[a-f0-9]+$", RegexOptions.CultureInvariant);
static bool IsLoopback(IPAddress? remote) => remote is not null
    && IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote);
static IResult Save(ArticleState? state) => state is null ? Results.NotFound() : Results.Ok(state);
static IResult SaveProfile(HttpContext http, Func<bool> save) =>
    http.Request.Headers["X-Noticias-Client"] != "1" ? Results.StatusCode(403)
        : save() ? Results.Ok(new { saved = true }) : Results.BadRequest();

record ReadingChange(bool? Read);
record SubscriptionChange(string[]? SourceIds);
record SavedChange(bool? Saved);
record InterestChange([property: JsonRequired] string? Interest);
record InterestReasonsChange(string[]? Reasons, string? Other);
record NoteChange([property: JsonRequired] string? Note);

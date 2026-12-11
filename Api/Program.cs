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
reader.MapGet("/api/sources", (NewsStore news) => news.Sources());
reader.MapPut("/api/refresh", (string? edition, HttpContext http, Collector collector) =>
{
    if (http.Request.Headers["X-Noticias-Client"] != "1") return Results.StatusCode(403);
    edition ??= EditionName.Main;
    if (!EditionName.Valid(edition)) return Results.BadRequest();
    var sources = collector.RequestRefresh(edition);
    var queued = sources.Count > 0;
    return Results.Json(new { queued, sources }, statusCode: queued ? 202 : 200);
});
reader.MapGet("/api/articles", (bool? unread, string? before, string? edition, HttpContext http, NewsStore news, SteamCovers covers) =>
    (before is not null && !IsArticleId(before)) || !EditionName.Valid(edition ?? EditionName.Main)
        ? Results.BadRequest()
        : Results.Ok(covers.WithCovers(news.List(HouseholdSession.UserId(http), edition ?? EditionName.Main, unread == true, before))));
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
feedback.MapPut("/note", (string id, NoteChange change, HttpContext http, NewsStore news) =>
{
    if (change.Note is { } text && (text.Length > 1000 || text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'))))
        return Results.BadRequest();
    return Save(news.SetNote(HouseholdSession.UserId(http), id, string.IsNullOrWhiteSpace(change.Note) ? null : change.Note.Trim()));
});

app.Run();
return 0;

static bool IsArticleId(string id) => id.Length == 64 && Regex.IsMatch(id, "^[a-f0-9]+$", RegexOptions.CultureInvariant);
static bool IsLoopback(IPAddress? remote) => remote is not null
    && IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote);
static IResult Save(ArticleState? state) => state is null ? Results.NotFound() : Results.Ok(state);

record ReadingChange(bool? Read);
record SavedChange(bool? Saved);
record InterestChange([property: JsonRequired] string? Interest);
record NoteChange([property: JsonRequired] string? Note);

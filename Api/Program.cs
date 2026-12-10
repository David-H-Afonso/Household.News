using System.Text.RegularExpressions;
using Household.News;

if (args is ["healthcheck"])
{
    using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await client.GetAsync("http://127.0.0.1:8080/healthz")).IsSuccessStatusCode ? 0 : 1; }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException) { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 4096);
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
builder.Services.AddHostedService<Collector>();

var app = builder.Build();
SQLitePCL.Batteries_V2.Init();
var store = app.Services.GetRequiredService<NewsStore>();
store.Initialize(app.Services.GetRequiredService<Catalog>().Sources);

app.Use(async (http, next) =>
{
    http.Response.Headers.CacheControl = "no-store";
    await next(http);
});
app.MapGet("/healthz", (NewsStore news) => news.Check() ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503));
app.MapGet("/api/sources", (NewsStore news) => news.Sources());
app.MapGet("/api/articles", (bool? unread, string? before, NewsStore news) =>
    before is not null && !Regex.IsMatch(before, "^[a-f0-9]{64}$")
        ? Results.BadRequest()
        : Results.Ok(news.List(unread == true, before)));
app.MapGet("/rss.xml", (HttpContext http, NewsStore news) => Results.Text(
    RssOutput.Build(news.List(false, null).Items, http.Request.Scheme + "://" + http.Request.Host),
    "application/rss+xml; charset=utf-8"));
app.MapPut("/api/articles/{id}/reading", (string id, ReadingChange change, HttpContext http, NewsStore news) =>
{
    // The nginx front authenticates every public request. A custom header and JSON only
    // permit the mutation from the intended client; the API grants no cross-origin access.
    if (http.Request.Headers["X-Noticias-Client"] != "1") return Results.StatusCode(403);
    if (change.Read is not bool read || !Regex.IsMatch(id, "^[a-f0-9]{64}$")) return Results.BadRequest();
    return news.SetRead(id, read) ? Results.NoContent() : Results.NotFound();
});

app.Run();
return 0;

record ReadingChange(bool? Read);

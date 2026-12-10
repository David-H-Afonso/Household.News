using System.Text.Json;
using System.Xml;

namespace Household.News;

public sealed class Collector(Catalog catalog, NewsStore store, FeedReader reader, ILogger<Collector> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!catalog.Collect) return;

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        do
        {
            var poll = store.PollStates();
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var rss = catalog.Sources.Where(source => source.Kind == "rss").GroupBy(source => new Uri(source.Url!).Host)
                .Where(group => !group.Any(source => poll[source.Id].RateLimited && poll[source.Id].NextAt > now))
                .SelectMany(group => group.Where(source => poll[source.Id].NextAt <= now).OrderBy(source => poll[source.Id].NextAt).Take(1))
                .OrderBy(source => poll[source.Id].NextAt).Take(4);
            var steamSources = catalog.Sources.Where(source => source.Kind == "steam").ToArray();
            var steamLast = steamSources.Select(source => poll[source.Id].CheckedAt ?? 0).DefaultIfEmpty().Max();
            var steamWaiting = steamSources.Any(source => poll[source.Id].RateLimited && poll[source.Id].NextAt > now);
            var steam = steamSources.Where(source => poll[source.Id].NextAt <= now)
                .OrderBy(source => poll[source.Id].NextAt).Take(!steamWaiting && now - steamLast >= 30 ? 1 : 0);
            await Task.WhenAll(rss.Concat(steam).Select(source => Poll(source, poll[source.Id], stoppingToken)));
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task Poll(NewsSource source, PollState previous, CancellationToken token)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        try
        {
            var result = await reader.Read(source, previous, token);
            var interval = source.Kind == "steam" ? 21600 : 900;
            store.Finish(source.Id, result.Items, new PollState(now + interval, now, now, result.ETag, result.LastModified), null);
        }
        catch (SourceLimited wait)
        {
            store.Finish(source.Id, [], previous with { NextAt = now + wait.WaitSeconds, CheckedAt = now, RateLimited = true }, "La fuente ha limitado las consultas.");
        }
        catch (Exception error) when (!token.IsCancellationRequested && error is HttpRequestException or IOException
            or InvalidOperationException or JsonException or XmlException or FormatException or KeyNotFoundException or OperationCanceledException)
        {
            store.Finish(source.Id, [], previous with { NextAt = now + 900, CheckedAt = now, RateLimited = false }, "No se pudo actualizar; se conservan las noticias anteriores.");
            log.LogWarning("No se pudo consultar la fuente {Source} ({Type}).", source.Id, error.GetType().Name);
        }
    }
}

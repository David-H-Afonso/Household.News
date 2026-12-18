using System.Text.Json;
using System.Threading.Channels;
using System.Xml;

namespace Household.News;

public sealed class Collector(Catalog catalog, NewsStore store, FeedReader reader, IConfiguration config, ILogger<Collector> log) : BackgroundService
{
    private const int RssInterval = 900;
    internal const int ManualMinimumInterval = 300;
    private readonly Channel<string> _refresh = Channel.CreateBounded<string>(2);
    private readonly Dictionary<string, HashSet<string>> _pending = [];

    public IReadOnlyList<string> RequestRefresh(Guid user, string edition)
    {
        if (!catalog.Collect) return [];
        var owned = store.Sources(user).Where(source => source.Kind == "rss").Select(source => source.Id).ToHashSet();
        var sources = RssDue(edition, store.PollStates(), Now(), owned).SelectMany(group => group).Select(source => source.Id).ToArray();
        if (sources.Length == 0) return sources;
        lock (_pending)
        {
            if (_pending.TryGetValue(edition, out var queue))
            {
                queue.UnionWith(sources);
                return sources;
            }
            if (_refresh.Writer.TryWrite(edition))
            {
                _pending.Add(edition, sources.ToHashSet());
                return sources;
            }
            return [];
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!catalog.Collect) return;

        var nextPoll = 0L;
        var nextCoverRepair = 0L;
        var repairCovers = catalog.Sources.Any(source => source.Id == NintenderosImages.SourceId);
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = Now();
            if (now >= nextPoll)
            {
                await Survey(null, stoppingToken);
                nextPoll = Now() + 15;
            }
            if (repairCovers && store.PollStates().ContainsKey(NintenderosImages.SourceId))
            {
                repairCovers = false;
                using var imageBudget = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                imageBudget.CancelAfter(TimeSpan.FromSeconds(18));
                try { await reader.FillNintendoArchive(imageBudget.Token); }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) { }
            }
            if (Now() >= nextCoverRepair)
            {
                nextCoverRepair = Now() + 300;
                using var publisherBudget = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                publisherBudget.CancelAfter(TimeSpan.FromSeconds(20));
                try { await reader.FillPublisherArchive(catalog, publisherBudget.Token); }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) { }
            }
            if (_refresh.Reader.TryRead(out var edition))
            {
                HashSet<string> selected;
                lock (_pending)
                {
                    selected = _pending[edition];
                    _pending.Remove(edition);
                }
                await Survey(edition, stoppingToken, selected);
                continue;
            }
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            wait.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, nextPoll - Now())));
            try { await _refresh.Reader.WaitToReadAsync(wait.Token); }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) { }
        }
    }

    private async Task Survey(string? edition, CancellationToken token, HashSet<string>? selected = null)
    {
        var poll = store.PollStates();
        var now = Now();
        var rss = RssDue(edition, poll, now, selected);
        if (edition is not null)
        {
            await Parallel.ForEachAsync(rss, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 4 },
                async (group, stop) =>
                {
                    await Poll(group[0], poll[group[0].Id], stop);
                });
            return;
        }

        var steamSources = catalog.Sources.Where(source => source.Kind == "steam").ToArray();
        var steamLast = steamSources.Select(source => poll[source.Id].CheckedAt ?? 0).DefaultIfEmpty().Max();
        var steamWaiting = steamSources.Any(source => poll[source.Id].RateLimited && poll[source.Id].NextAt > now);
        var steam = steamSources.Where(source => poll[source.Id].NextAt <= now)
            .OrderBy(source => poll[source.Id].NextAt).Take(!steamWaiting && now - steamLast >= 30 ? 1 : 0);
        await Task.WhenAll(rss.Take(4).Select(group => group[0]).Concat(steam).Select(source => Poll(source, poll[source.Id], token)));
    }

    private NewsSource[][] RssDue(string? edition, IDictionary<string, PollState> poll, long now, HashSet<string>? selected) =>
        catalog.Sources.Concat(store.PersonalSources()).Where(source => source.Kind == "rss" && poll.ContainsKey(source.Id))
            .GroupBy(source => new Uri(source.Url!).Host)
            .Where(group => !group.Any(source => poll[source.Id].RateLimited && poll[source.Id].NextAt > now))
            .Where(group => edition is null || group.All(source => (poll[source.Id].CheckedAt ?? 0) <= now - ManualMinimumInterval))
            .Select(group => group.Where(source => (selected is null || selected.Contains(source.Id)) && Eligible(source, poll[source.Id], now, edition))
                .OrderBy(source => poll[source.Id].NextAt).Take(1).ToArray())
            .Where(group => group.Length > 0).OrderBy(group => poll[group[0].Id].NextAt).ToArray();

    private static bool Eligible(NewsSource source, PollState previous, long now, string? edition) =>
        edition is null ? previous.NextAt <= now : source.Edition == edition &&
        (previous.NextAt <= now || previous.LastSuccessAt == previous.CheckedAt && !previous.RateLimited);

    private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private async Task Poll(NewsSource source, PollState previous, CancellationToken token)
    {
        var now = Now();
        try
        {
            var result = await reader.Read(source, previous, token);
            var interval = source.Kind == "steam" ? 21600 : RssInterval;
            store.Finish(source.Id, result.Items, new PollState(now + interval, now, now, result.ETag, result.LastModified), null);
        }
        catch (SourceLimited wait)
        {
            store.Finish(source.Id, [], previous with { NextAt = now + wait.WaitSeconds, CheckedAt = now, RateLimited = true }, "La fuente ha limitado las consultas.");
        }
        catch (Exception error) when (!token.IsCancellationRequested && error is HttpRequestException or IOException
            or InvalidOperationException or JsonException or XmlException or FormatException or KeyNotFoundException or OperationCanceledException)
        {
            var message = error is HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError }
                ? config[$"News:SourceTlsNotice:{source.Id}"] ?? "El servidor no pudo verificar el HTTPS de la fuente. Se conservan los titulares guardados."
                : "No se pudo actualizar; se conservan las noticias anteriores.";
            store.Finish(source.Id, [], previous with { NextAt = now + RssInterval, CheckedAt = now, RateLimited = false }, message);
            log.LogWarning("No se pudo consultar la fuente {Source} ({Type}).", source.Id, error.GetType().Name);
        }
    }
}

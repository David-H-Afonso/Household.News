using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;

namespace Household.News;

public sealed class NewsRanking(IConfiguration configuration, NewsStore store, Catalog catalog) : IDisposable
{
    private const int CandidateLimit = 400;
    private const int PageSize = 40;
    private const int ConcentrationPenalty = 11;
    private const int MaxConcentrationPenalty = 66;
    private const int GameRepeatPenalty = 8;
    private const int FollowedGameBonus = 12;
    private const int RepeatedTitlePenalty = 24;
    private const int InterestedBonus = 3;
    private const int DismissedPenalty = 30;
    private static readonly (int Weight, Regex Pattern)[] Preferences =
    [
        (26, Pattern(@"announces? (?:a |the )?new (?:game|rpg)|new game announced|anuncia (?:un |su )?nuevo (?:juego|videojuego)|world premiere")),
        (24, Pattern(@"release date|launch(?:es|ing) (?:on|in)|fecha de lanzamiento|se lanzará|llegará el \d")),
        (22, Pattern(@"gameplay|tr[aá]iler|(?:official|launch|reveal) trailer")),
        (22, Pattern(@"dlc|new expansion|first expansion|nueva expansi[oó]n|primera expansi[oó]n")),
        (24, Pattern(@"final (?:content |major )?update|[úu]ltima actualizaci[oó]n|fin del soporte")),
        (26, Pattern(@"system requirements|pc requirements|requisitos (?:de pc|mínimos|recomendados)|performance (?:test|analysis|comparison)|análisis de rendimiento|comparativa de rendimiento|frame rate test")),
        (28, Pattern(@"copies sold|units sold|million copies|millones de copias|copias vendidas|sales figures|cifras de ventas")),
        (28, Pattern(@"(?:acquires?|acquisition of) .+|financial results|quarterly earnings|studio closure|studio layoffs|cierra (?:el |su )?estudio|adquisición de|resultados financieros|despidos (?:en|de)|gaming market|mercado de videojuegos")),
        (8, Pattern(@"patch notes|patch \d|update \d|notas del parche|parche \d|actualización \d|filtración|leaks?|rumou?rs?|event recap|resumen del evento|curiosidades")),
        (-22, Pattern(@"how to|walkthrough|beginner.s guide|guía (?:de|para)|trucos para|free to keep|free games|juegos gratis|descuento|(?:steam|eshop) sale|preorder bonus|merchandise|merchandising|collector.s edition|edición coleccionista")),
    ];

    private readonly MemoryCache _snapshots = new(new MemoryCacheOptions { SizeLimit = 64 });
    private readonly Guid? _owner = Guid.TryParse(configuration["News:PersonalizationUserId"], out var owner) ? owner : null;
    private readonly string[] _followedGames = catalog.Sources.Where(source => source.Kind == "steam")
        .Select(source => Normalize(source.Name)).Where(name => name.Length >= 8)
        .Distinct().OrderByDescending(name => name.Length).ToArray();

    public ArticlePage? List(Guid user, bool unread, bool includeDismissed, string? before)
    {
        Snapshot? snapshot;
        var index = 0;
        string key;
        if (before is null)
        {
            key = Guid.NewGuid().ToString("N");
            var items = store.List(user, EditionName.Main, false, null, includeDismissed, CandidateLimit);
            snapshot = new Snapshot(user, unread, includeDismissed, Rank(items.Items, user == _owner), items.Next);
            _snapshots.Set(key, snapshot, new MemoryCacheEntryOptions().SetSize(1).SetSlidingExpiration(TimeSpan.FromMinutes(30)));
        }
        else
        {
            var parts = before.Split(':');
            if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out _) ||
                !int.TryParse(parts[1], out index) || index < 0 ||
                !_snapshots.TryGetValue(parts[0], out snapshot) || snapshot is null ||
                snapshot.User != user || snapshot.Unread != unread || snapshot.IncludeDismissed != includeDismissed ||
                index > snapshot.Ids.Length)
                return null;
            key = parts[0];
        }

        var batch = store.ReadRanked(user, snapshot.Ids[index..], unread, includeDismissed, PageSize + 1);
        if (batch.Count > PageSize)
        {
            var next = Array.IndexOf(snapshot.Ids, batch[PageSize - 1].Id, index) + 1;
            return new ArticlePage(batch.Take(PageSize).ToArray(), $"{key}:{next}");
        }
        return new ArticlePage(batch, snapshot.Tail);
    }

    private string[] Rank(IReadOnlyList<Article> articles, bool personalized)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var candidates = articles.Select(article =>
        {
            var title = Normalize(article.Title);
            var game = personalized ? FollowedGame(article, title) : null;
            return (Article: article, Score: BaseScore(article, personalized, now) + (game is null ? 0 : FollowedGameBonus),
                Title: title, Game: game);
        }).ToList();
        var sources = new Dictionary<string, int>();
        var games = new Dictionary<string, int>();
        var titles = new HashSet<string>();
        var urls = new HashSet<string>(StringComparer.Ordinal);
        var ranked = new List<string>(candidates.Count);
        while (candidates.Count > 0)
        {
            var best = candidates.MaxBy(candidate => candidate.Score
                - Math.Min(MaxConcentrationPenalty, ConcentrationPenalty * sources.GetValueOrDefault(candidate.Article.SourceId))
                - (candidate.Game is null ? 0 : GameRepeatPenalty * Math.Min(4, games.GetValueOrDefault(candidate.Game)))
                - (titles.Contains(candidate.Title) || urls.Contains(candidate.Article.Url) ? RepeatedTitlePenalty : 0));
            ranked.Add(best.Article.Id);
            sources[best.Article.SourceId] = sources.GetValueOrDefault(best.Article.SourceId) + 1;
            titles.Add(best.Title);
            urls.Add(best.Article.Url);
            if (best.Game is { } game) games[game] = games.GetValueOrDefault(game) + 1;
            candidates.Remove(best);
        }
        return ranked.ToArray();
    }

    private static double BaseScore(Article article, bool personalized, long now)
    {
        var hours = Math.Max(0, now - (article.PublishedAt ?? 0)) / 3600d;
        var score = 60 - 12 * Math.Log2(1 + hours / 24);
        if (article.Interest == "not-interested") score -= DismissedPenalty;
        if (!personalized) return score;
        if (article.Interest == "interested") score += InterestedBonus;
        if (article.SourceId is "xataka-componentes" or "xataka-ia" or "muylinux") return score;
        var matches = Preferences.Where(rule => rule.Pattern.IsMatch(article.Title)).Select(rule => rule.Weight);
        var weights = matches.ToArray();
        // A release date inside a roundup still gets its full weight.
        return score + weights.Where(weight => weight > 0).DefaultIfEmpty().Max()
            + weights.Where(weight => weight < 0).DefaultIfEmpty().Min();
    }

    private string? FollowedGame(Article article, string title)
    {
        if (article.Kind == "steam") return Normalize(article.Source);
        var padded = $" {title} ";
        return _followedGames.FirstOrDefault(name => padded.Contains($" {name} ", StringComparison.Ordinal));
    }

    private static string Normalize(string input) =>
        string.Join(' ', Regex.Matches(input.ToLowerInvariant(), @"[\p{L}\d]+").Select(match => match.Value));

    private static Regex Pattern(string expression) =>
        new(@"\b(?:" + expression + @")\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public void Dispose() => _snapshots.Dispose();

    private sealed record Snapshot(Guid User, bool Unread, bool IncludeDismissed, string[] Ids, string? Tail);
}

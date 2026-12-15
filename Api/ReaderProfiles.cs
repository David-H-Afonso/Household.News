using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;

namespace Household.News;

public sealed record GameProfile(string Kind, int Version, [property: JsonRequired] bool Enabled, int[] FollowedAppIds,
    Dictionary<string, int> Topics, Dictionary<string, int[]> Sections);
public sealed record SourceProfile(string Kind, int Version, Dictionary<string, int> Weights,
    Dictionary<string, string[]> Sections, string[]? SubscribedSourceIds = null, PersonalFeed[]? CustomFeeds = null);
public sealed record PersonalFeed(string Name, string Url, string Edition, string? Id = null);

public sealed class ReaderProfiles(IConfiguration configuration, NewsStore store, Catalog catalog)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Guid? _legacyOwner = Guid.TryParse(configuration["News:PersonalizationUserId"], out var owner) ? owner : null;
    private readonly HashSet<int> _games = catalog.Sources.Where(s => s.Kind == "steam").Select(s => s.AppId!.Value).ToHashSet();
    private readonly HashSet<string> _sources = catalog.Sources.Where(s => s.Kind == "rss").Select(s => s.Id).ToHashSet();

    public GameProfile Games(Guid user) => Read<GameProfile>(user, "games") ??
        new("games", 1, user == _legacyOwner, _games.Order().ToArray(), NewsRanking.DefaultTopics(), []);

    public SourceProfile Sources(Guid user) => Read<SourceProfile>(user, "sources") ??
        new("sources", 1, [], [], []);

    public object Export(Guid user, string kind)
    {
        if (kind == "games")
        {
            var profile = Games(user);
            return new
            {
                profile.Kind, profile.Version, profile.Enabled, profile.FollowedAppIds, profile.Topics, profile.Sections,
                catalog = catalog.Sources.Where(s => s.Kind == "steam").Select(s => new { s.AppId, s.Name }),
            };
        }
        var source = Sources(user);
        return new
        {
            source.Kind, source.Version, source.Weights, source.Sections,
            subscribedSourceIds = source.SubscribedSourceIds ?? [],
            customFeeds = source.CustomFeeds ?? [],
            catalog = catalog.Sources.Where(s => s.Kind == "rss").Concat(PrivateSources(source))
                .Select(s => new { s.Id, s.Name, s.Url, s.Edition, s.Personal }),
        };
    }

    public bool Save(Guid user, GameProfile? p)
    {
        if (p is null || !Valid(p)) return false;
        store.SaveProfile(user, p.Kind, JsonSerializer.Serialize(p, Json));
        return true;
    }

    public bool Save(Guid user, SourceProfile? p)
    {
        if (p is null) return false;
        var current = Sources(user);
        var definitions = p.CustomFeeds ?? current.CustomFeeds ?? [];
        if (definitions.Length > 35) return false;
        var feeds = new List<PersonalFeed>();
        var subscribe = new HashSet<string>(p.SubscribedSourceIds ?? current.SubscribedSourceIds ?? []);
        if (p.SubscribedSourceIds is { } supplied && supplied.Length != subscribe.Count) return false;
        foreach (var feed in definitions)
        {
            if (feed is null || Normalize(feed) is not { } normalized) return false;
            var existing = catalog.Sources.FirstOrDefault(source => source.Kind == "rss" && source.Edition == normalized.Edition
                && source.Url == normalized.Url);
            if (existing is not null)
            {
                if (feed.Id is not null) return false;
                subscribe.Add(existing.Id);
                continue;
            }
            if (feed.Id is null) subscribe.Add(normalized.Id!);
            feeds.Add(normalized);
        }
        var normalizedProfile = p with
        {
            CustomFeeds = feeds.ToArray(),
            SubscribedSourceIds = p.SubscribedSourceIds is not null ? subscribe.ToArray()
                : p.CustomFeeds is not null
                    ? subscribe.Where(id => !id.StartsWith("rss-personal-", StringComparison.Ordinal) || feeds.Any(feed => feed.Id == id)).ToArray()
                    : null,
        };
        if (!Valid(normalizedProfile)) return false;
        // Earlier source exports did not contain subscriptions. Importing one only edits preferences.
        store.SaveSourceProfile(user, normalizedProfile);
        return true;
    }

    public bool AddFeed(Guid user, PersonalFeed feed)
    {
        if (feed.Id is not null || Normalize(feed) is not { } normalized) return false;
        var current = Sources(user);
        if (current.CustomFeeds?.Any(item => item.Id == normalized.Id) == true)
            return Subscribe(user, [.. (current.SubscribedSourceIds ?? []).Append(normalized.Id!).Distinct()]);
        return Save(user, current with { CustomFeeds = [.. (current.CustomFeeds ?? []), feed] });
    }

    public bool Subscribe(Guid user, string[]? ids)
    {
        var personal = PrivateSources(Sources(user)).Select(feed => feed.Id).ToHashSet();
        if (ids is null || !ValidSubscriptions(ids, personal)) return false;
        var empty = JsonSerializer.Serialize(new SourceProfile("sources", 1, [], [], ids), Json);
        store.UpdateSubscriptions(user, empty, JsonSerializer.Serialize(ids, Json));
        return true;
    }

    internal bool Valid(GameProfile p, bool backup = false) => p is { Kind: "games", Version: 1, FollowedAppIds: not null, Topics: not null } &&
        p.FollowedAppIds.Length <= 350 && p.FollowedAppIds.Distinct().Count() == p.FollowedAppIds.Length &&
        p.FollowedAppIds.All(id => ValidGame(id, backup)) && p.Topics.All(x => NewsRanking.KnownTopic(x.Key) && ValidWeight(x.Value)) &&
        ValidSections(p.Sections, id => ValidGame(id, backup));

    internal bool Valid(SourceProfile p, bool backup = false)
    {
        if (p is not { Kind: "sources", Version: 1, Weights: not null } || p.CustomFeeds is { Length: > 35 }) return false;
        var personal = new HashSet<string>();
        foreach (var feed in p.CustomFeeds ?? [])
            if (feed is not { Id: not null } || Normalize(feed) != feed || !personal.Add(feed.Id)) return false;
        return p.Weights.Count <= 350 && p.Weights.All(x => ValidSource(x.Key, personal, backup) && ValidWeight(x.Value)) &&
            ValidSections(p.Sections, id => ValidSource(id, personal, backup)) &&
            (p.SubscribedSourceIds is null || ValidSubscriptions(p.SubscribedSourceIds, personal, backup));
    }

    private bool ValidSubscriptions(string[] ids, HashSet<string> personal, bool backup = false) => ids.Length <= 350 &&
        ids.Distinct().Count() == ids.Length && ids.All(id => ValidSource(id, personal, backup));

    private bool ValidGame(int id, bool backup) => id > 0 && (backup || _games.Contains(id));
    private bool ValidSource(string? id, HashSet<string> personal, bool backup) => id is { Length: > 0 and <= 60 } &&
        id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-') &&
        (id.StartsWith("rss-personal-", StringComparison.Ordinal) ? personal.Contains(id) : backup || _sources.Contains(id));

    private static PersonalFeed? Normalize(PersonalFeed feed)
    {
        if (feed.Name is not { Length: > 0 and <= 80 } || feed.Name.Trim() != feed.Name ||
            feed.Name.Any(char.IsControl) || !EditionName.Valid(feed.Edition) || PublicFeedHttp.Address(feed.Url) is not { } uri)
            return null;
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(feed.Edition + "\n" + uri.AbsoluteUri)))[..40];
        var id = "rss-personal-" + hash;
        return feed.Id is null || feed.Id == id ? feed with { Id = id, Url = uri.AbsoluteUri } : null;
    }

    private static IEnumerable<NewsSource> PrivateSources(SourceProfile profile) =>
        (profile.CustomFeeds ?? []).Select(feed => new NewsSource(feed.Id!, "rss", feed.Name, feed.Url, null, feed.Edition, Personal: true));

    public string[] SectionSources(Guid user, string section)
    {
        if (!ValidName(section)) return [];
        var games = Games(user).Sections.GetValueOrDefault(section) ?? [];
        var profile = Sources(user);
        var sources = profile.Sections.GetValueOrDefault(section) ?? [];
        var gameIds = games.ToHashSet();
        return catalog.Sources.Concat(PrivateSources(profile)).Where(s => s.AppId is int id ? gameIds.Contains(id) : sources.Contains(s.Id))
            .Select(s => s.Id).ToArray();
    }

    private T? Read<T>(Guid user, string kind) where T : class =>
        store.Profile(user, kind) is string json ? JsonSerializer.Deserialize<T>(json, Json) : null;

    private static bool ValidSections<T>(Dictionary<string, T[]>? sections, Func<T, bool> known) =>
        sections is { Count: <= 20 } && sections.All(x => ValidName(x.Key) && x.Value is { Length: > 0 } &&
            x.Value.Length <= 350 && x.Value.Distinct().Count() == x.Value.Length && x.Value.All(known));

    private static bool ValidName(string name) =>
        name.Length is > 0 and <= 48 && name.Trim() == name && !name.Any(char.IsControl);

    private static bool ValidWeight(int weight) => weight is >= -40 and <= 40;
}

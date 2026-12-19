using System.Text.Json;
using Household.News;
using Microsoft.Extensions.Configuration;

var root = Path.Combine(Path.GetTempPath(), "household-news-bridge-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var file = Path.Combine(root, "news.db");
    var store = new NewsStore(file);
    var user = Guid.NewGuid();
    var other = Guid.NewGuid();
    var sources = new[]
    {
        new NewsSource("game", "rss", "Games", "https://www.eurogamer.es/feed", null),
        new NewsSource("politics", "rss", "Spain", "https://www.europapress.es/rss/rss.aspx?ch=66", null, EditionName.Spain),
    };
    SQLitePCL.Batteries_V2.Init();
    store.Initialize(sources);
    var configForProfiles = new ConfigurationBuilder().Build();
    var readerProfiles = new ReaderProfiles(configForProfiles, store, new Catalog(sources, false, ""));
    var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    var check = new PollState(now+900, now, now, null, null);
    var vidaFilters = new SourceFilters(
        UrlSegmentsExcluded: ["cine", "series", "television", "tv", "comics", "comic", "literatura", "ecommerce", "compras", "ofertas", "seleccion", "selecciones"]);
    var vida = new NewsSource("vidaextra", "rss", "VidaExtra", "https://www.vidaextra.com/feedburner.xml", null, Filters: vidaFilters);
    var plain = new NewsSource("plain", "rss", "Plain", "https://example.com/feed", null);
    Assert(!SourceFilter.Allows(vida, new FeedMetadata([], "https://www.vidaextra.com/cine/pelicula")), "movie URL is excluded");
    Assert(!SourceFilter.Allows(vida, new FeedMetadata([], "https://www.vidaextra.com/series/serie")), "series URL is excluded");
    Assert(!SourceFilter.Allows(vida, new FeedMetadata([], "https://www.vidaextra.com/comics/comic")), "comic URL is excluded");
    Assert(!SourceFilter.Allows(vida, new FeedMetadata([], "https://www.vidaextra.com/literatura/libro")), "literature URL is excluded");
    Assert(SourceFilter.Allows(vida, new FeedMetadata([], "https://www.vidaextra.com/rpg/final-fantasy")), "RPG URL remains visible");
    Assert(SourceFilter.Allows(vida, new FeedMetadata([], "https://www.vidaextra.com/industria/sony")), "industry URL remains visible");
    Assert(SourceFilter.Allows(vida, new FeedMetadata([], "https://www.vidaextra.com/accion/saros-menciona-una-pelicula")), "movie mention in game section remains visible");
    Assert(SourceFilter.Allows(plain, new FeedMetadata([], "https://example.com/cine/unchanged")), "unfiltered source remains unchanged");

    var vidaStore = new NewsStore(Path.Combine(root, "vida.db"));
    vidaStore.Initialize([vida]);
    var vidaProfiles = new ReaderProfiles(configForProfiles, vidaStore, new Catalog([vida], false, ""));
    Assert(vidaProfiles.Subscribe(user, ["vidaextra"]), "subscribe VidaExtra in the isolated fixture");
    vidaStore.Finish("vidaextra", [
        new Article(new string('a',64), "vidaextra", "VidaExtra", "rss", "Película", "https://www.vidaextra.com/cine/pelicula", now),
        new Article(new string('b',64), "vidaextra", "VidaExtra", "rss", "Industria", "https://www.vidaextra.com/industria/sony", now+1)
    ], check, null);
    Assert(vidaStore.List(user, EditionName.Main, false, null).Items.Single().Url.Contains("/industria/"), "historical movie is filtered and industry remains");
    vidaStore.SetNote(user, new string('a',64), "Historia conservada");
    var withoutFilters = vida with { Filters = null };
    var reopened = new NewsStore(Path.Combine(root, "vida.db"));
    reopened.Initialize([withoutFilters]);
    Assert(reopened.List(user, EditionName.Main, false, null).Items.Any(a => a.Url.Contains("/cine/")), "removing the source filter recovers the article");
    Assert(reopened.GetState(user, new string('a',64))?.Note == "Historia conservada", "restored article retains its private state");

    var articles = Enumerable.Range(1, 80).Select(i => new Article(i.ToString("x64"), "game", "Games", "rss",
        "Story " + i, "https://www.eurogamer.es/story/" + i, now - i)).ToArray();
    store.Finish("game", articles, check, null);
    store.Finish("politics", [new Article(new string('f',64), "politics", "Spain", "rss", "Politics",
        "https://www.europapress.es/story", now+1)], check, null);
    var chosen = articles[0];
    Assert(store.List(user, EditionName.Main, false, null).Items.Count == 0 && store.PollStates().Count == 0,
        "catalog RSS with preserved articles are opt-in and not polled initially");
    Assert(readerProfiles.Subscribe(user, ["game"]) && store.PollStates().ContainsKey("game"), "subscribe a verified RSS");
    Assert(store.List(other, EditionName.Main, false, null).Items.Count == 0, "RSS subscriptions do not affect another account");
    Assert(readerProfiles.Subscribe(other, ["game"]) && !readerProfiles.Subscribe(other, ["made-up-feed"]), "separate and verified subscriptions");
    var publicImage = "https://images.rpgsite.net/article.jpg";
    var publicArticle = articles[1] with { ImageUrl = publicImage };
    store.Finish("game", [publicArticle], check, null);
    Assert(store.ArticleArtwork(user, publicArticle.Id) == publicImage &&
        store.ArticleArtwork(other, publicArticle.Id) == publicImage, "public RSS artwork is available to authenticated readers");
    Assert(!readerProfiles.AddFeed(user, new PersonalFeed("Invalid", "https://localhost/feed", EditionName.Main)),
        "personal feed rejects local destinations");
    var personal = new PersonalFeed("Newspaper", "https://example.com/news/feed", EditionName.Spain);
    Assert(readerProfiles.AddFeed(user, personal), "add personal source without changing the existing catalog");
    var feedId = readerProfiles.Sources(user).CustomFeeds!.Single().Id!;
    Assert(store.Sources(user).Any(s => s.Id == feedId) && store.Sources(other).All(s => s.Id != feedId)
        && !readerProfiles.Subscribe(other, [feedId]), "personal source is not exposed or selectable from another profile");
    var personalImage = "https://example.com/news/article.jpg";
    var privateArticle = new Article(new string('c', 64), feedId, "Newspaper", "rss", "Private image",
        "https://example.com/news/article", now, personalImage);
    store.Finish(feedId, [privateArticle], check, null);
    Assert(store.ArticleArtwork(user, privateArticle.Id) == personalImage &&
        store.ArticleArtwork(other, privateArticle.Id) is null,
        "personal artwork remains limited to its subscribing account");
    Assert(readerProfiles.AddFeed(other, personal with { Name = "Another label" }) &&
        readerProfiles.Sources(other).CustomFeeds!.Single().Id == feedId &&
        store.PollStates().Keys.Count(id => id == feedId) == 1, "same canonical personal source is collected once");
    store.Initialize(sources);
    Assert(store.Sources(user).Any(s => s.Id == feedId), "personal source is preserved on restart");
    Assert(readerProfiles.Subscribe(user, ["game"]) && readerProfiles.Subscribe(other, ["game"]), "reset test subscriptions");
    Assert(store.SetRead(user, chosen.Id, true)?.ReadAt is not null, "initial read");
    Assert(store.SetNote(user, chosen.Id, "Private note")?.Note == "Private note", "private note saved");
    var payload = JsonSerializer.SerializeToElement(PhoneBoxBridge.Snapshot(store, user), new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var rows = payload.GetProperty("items");
    Assert(rows.GetArrayLength() == 72 && rows[0].GetProperty("read").GetBoolean(), "snapshot and read state");
    Assert(rows.EnumerateArray().All(row => row.GetProperty("source").GetString() == "game"), "edition scope");
    Assert(!rows[0].TryGetProperty("note", out _) && !rows[0].TryGetProperty("url", out _), "private fields stay off panel");
    var slot = rows[0].GetProperty("slot").GetInt32();
    Assert(PhoneBoxBridge.Open(store, user, slot) == chosen.Url, "open resolves exact article");
    Assert(store.List(other, EditionName.Main, false, null).Items[0].ReadAt is null, "other account isolated");
    Assert(store.SetRead(user, chosen.Id, false)?.ReadAt is null, "unread update");
    Assert(!JsonSerializer.SerializeToElement(PhoneBoxBridge.Snapshot(store, user), new JsonSerializerOptions(JsonSerializerDefaults.Web))
        .GetProperty("items")[0].GetProperty("read").GetBoolean(), "mobile unread reflected on next snapshot");
    var hidden = store.SetInterest(user, chosen.Id, "not-interested");
    Assert(hidden?.Interest == "not-interested" && hidden.SavedAt is not null && hidden.InterestUpdatedAt is not null
        && hidden.Note == "Private note" && hidden.ReadAt is not null, "negative interest marks read and retains the private note");
    // Recreate the previous schema around an existing rating, then run startup migration.
    using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file}"))
    {
        db.Open();
        using var migrationFixture = db.CreateCommand();
        migrationFixture.CommandText = """
            ALTER TABLE article_state DROP COLUMN interest_reasons;
            ALTER TABLE article_state DROP COLUMN interest_other;
            """;
        migrationFixture.ExecuteNonQuery();
    }
    store.Initialize(sources);
    Assert(store.GetState(user, chosen.Id) is { Interest: "not-interested", Note: "Private note", Reasons: null },
        "preexisting rating and note survive schema upgrade");
    Assert(store.SetReasons(other, chosen.Id, ["duplicate"], null) is null, "cannot write reasons without own negative rating");
    Assert(store.SetReasons(user, chosen.Id, ["duplicate", "other"], "Same announcement")?.OtherReason == "Same announcement", "reasons saved");
    var reopenedStore = new NewsStore(file);
    reopenedStore.Initialize(sources);
    var reread = reopenedStore.List(user, EditionName.Main, false, null, includeDismissed: true).Items[0];
    Assert(reread.Reasons?.SequenceEqual(["duplicate", "other"]) == true && reread.OtherReason == "Same announcement",
        "multiple reasons are visible on reload");
    Assert(store.List(user, EditionName.Main, false, null).Items.All(article => article.Id != chosen.Id), "hidden for this user");
    Assert(store.List(other, EditionName.Main, false, null).Items.Any(article => article.Id == chosen.Id), "other user can still see it");
    var visible = PhoneBoxBridge.Latest(store, user);
    Assert(PhoneBoxBridge.Open(store, user, slot) is null && visible.All(article => article.Id != chosen.Id), "hidden from PhoneBox");
    Assert(visible.Count == 72 && visible[^1].Id == articles[72].Id, "hidden article backfilled in chronological order");
    Assert(store.SetInterest(user, chosen.Id, null)?.Interest is null && store.List(user, EditionName.Main, false, null).Items.Any(article => article.Id == chosen.Id), "undo hidden");
    Assert(store.GetState(user, chosen.Id) is { ReadAt: not null, Reasons: null }, "withdrawal preserves reading and clears reasons");
    Assert(readerProfiles.Subscribe(user, []) && store.GetState(user, chosen.Id)?.ReadAt is not null &&
        store.List(user, EditionName.Main, false, null).Items.Count == 0, "unsubscribing preserves private article state");
    Assert(readerProfiles.Subscribe(user, ["game"]) && store.List(user, EditionName.Main, false, null).Items[0].ReadAt is not null,
        "subscribing again recovers the historical state");
    Assert(store.SetInterest(other, chosen.Id, "interested") is { ReadAt: not null, FirstOpenedAt: null },
        "positive interest marks read without registering an open");
    Assert(store.SetRead(other, chosen.Id, false)?.ReadAt is null, "explicit unread remains available after rating");

    var rankingStore = new NewsStore(Path.Combine(root, "ranking.db"));
    var rankingSources = new[] { sources[0], new NewsSource("publisher", "rss", "Publisher", "https://www.gematsu.com/feed", null) };
    rankingStore.Initialize(rankingSources);
    rankingStore.Finish("game", articles.Select(a => a with { Title = $"Guía para completar {a.Title}" }).ToArray(), check, null);
    var coverage = articles.Take(35).Select((a, i) => a with
    {
        Id = (i + 300).ToString("x64"),
        SourceId = "publisher",
        Title = i < 2 ? new[] { "Studio reports record financial results", "Alcanza cinco millones de copias vendidas" }[i] : $"Headline {i}",
        PublishedAt = now - 3600 - i,
    }).ToArray();
    rankingStore.Finish("publisher", coverage, check, null);
    var rankingConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["News:PersonalizationUserId"] = user.ToString(),
    }).Build();
    var rankingCatalog = new Catalog(rankingSources, false, "");
    var profiles = new ReaderProfiles(rankingConfig, rankingStore, rankingCatalog);
    Assert(profiles.Subscribe(user, ["game", "publisher"]), "rank subscribed media");
    Assert(profiles.Subscribe(other, ["publisher"]), "other reader has separate subscription");
    using var ranking = new NewsRanking(rankingStore, rankingCatalog, profiles);
    var first = ranking.List(user, true, true, null)!;
    Assert(first.Items.Take(2).Select(a => a.Id).ToHashSet().SetEquals(coverage.Take(2).Select(a => a.Id)),
        "industry and sales rank ahead of newer guides");
    Assert(first.Items.Count(a => a.SourceId == "game") < 40, "ranking diversifies a chronological page dominated by one source");
    var nextCursor = first.Next!;
    rankingStore.SetRead(user, first.Items[^1].Id, true);
    var second = ranking.List(user, true, true, nextCursor)!;
    Assert(second.Items.Count == 40 && !second.Items.Select(a => a.Id).Intersect(first.Items.Select(a => a.Id)).Any(),
        "snapshot pagination remains stable after rating the boundary article");
    Assert(ranking.List(other, true, true, nextCursor) is null, "snapshot belongs to its account");
    Assert(profiles.Save(other, profiles.Games(other) with { Enabled = true, Topics = new() { ["industry"] = 40 } }),
        "saving a game profile does not require the legacy account");
    Assert(profiles.Games(other).Enabled && !profiles.Games(user).Topics.ContainsValue(40), "game preferences are per account");
    Assert(!profiles.Save(other, profiles.Games(other) with { Topics = new() { ["industry"] = 41 } }), "profile weights are bounded");
    Assert(profiles.Save(other, new SourceProfile("sources", 1, new() { ["publisher"] = 15 }, new() { ["Industria"] = ["publisher"] })),
        "separately import a source profile");
    Assert(profiles.Games(other).Topics["industry"] == 40 && profiles.SectionSources(user, "Industria").Length == 0,
        "source profile is isolated from other accounts and the game profile");
    var sectionPage = ranking.List(other, false, true, null, "Industria")!;
    Assert(sectionPage.Items.Count == coverage.Length && sectionPage.Items.All(a => a.SourceId == "publisher"),
        "personal section filters the feed before ranking");

    store.SetInterest(user, chosen.Id, "not-interested");
    store.SetReasons(user, chosen.Id, ["other"], "Copied note");
    using var backups = new ReaderBackups(store, readerProfiles);
    var backup = backups.Export(user);
    var copy = new NewsStore(Path.Combine(root, "restore.db"));
    copy.Initialize(sources);
    var copyProfiles = new ReaderProfiles(configForProfiles, copy, new Catalog(sources, false, ""));
    using var restore = new ReaderBackups(copy, copyProfiles);
    var data = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(backup, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    Assert(restore.Import(other, new BackupChunk(Guid.NewGuid(), 0, data, true)) is
        Microsoft.AspNetCore.Http.IStatusCodeHttpResult { StatusCode: 200 } && copy.GetState(other, chosen.Id) is null,
        "states for missing articles wait without adding shared articles");
    Assert(copy.Sources(other).Single().Id == "game" && copy.Sources(user).Count == 0, "restore only the signed-in reader's subscriptions");
    copy.Finish("game", [chosen], check, null);
    Assert(copy.GetState(other, chosen.Id) is { Interest: "not-interested", OtherReason: "Copied note", ReadAt: not null }
        && copy.GetState(user, chosen.Id)?.Interest is null, "saved state reattaches to the same article without leaking between users");
    copy.SetInterest(other, chosen.Id, null);
    Assert(restore.Import(other, new BackupChunk(Guid.NewGuid(), 0, data, true)) is
        Microsoft.AspNetCore.Http.IStatusCodeHttpResult { StatusCode: 200 } &&
        copy.GetState(other, chosen.Id)?.Interest == "not-interested", "restore merges existing article states");
    Console.WriteLine("News: ratings, read state, reasons, ranking and snapshot pagination passed.");
    Assert(PhoneBoxBridge.Open(store, user, -1) is null && PhoneBoxBridge.Open(store, user, 0x10000000) is null, "invalid slots rejected");

    var local = new[] { "http://127.0.0.1/admin", "http://127.0.0.1./admin", "https://house.local/",
        "https://house.local./", "https://foo.localhost/", "https://foo.localhost./" }
        .Select((url, i) => new Article((0x1000+i).ToString("x64"), "game", "Games", "rss", "Unsafe", url, now+1)).ToArray();
    store.Finish("game", local, check, null);
    foreach (var article in local)
        Assert(PhoneBoxBridge.Open(store, user, PhoneBoxBridge.Slot(article.Id)) is null, "local URL rejected: " + article.Url);
    var localRows = store.List(user, EditionName.Main, false, null).Items.Where(article => local.Any(x => x.Id == article.Id)).ToArray();
    Assert(localRows.Length == local.Length && localRows.All(article => article.ReadAt is null), "unsafe links do not record an open");
    var sameSlot = new[] { 0x1853, 0x58bf }.Select((id, i) => new Article(id.ToString("x64"), "game", "Games", "rss",
        "Collision " + id, "https://www.eurogamer.es/collision/" + id, now+10-i)).ToArray();
    Assert(PhoneBoxBridge.Slot(sameSlot[0].Id) == PhoneBoxBridge.Slot(sameSlot[1].Id), "fixture collision");
    store.Finish("game", sameSlot, check, null);
    var collisionPayload = JsonSerializer.SerializeToElement(PhoneBoxBridge.Snapshot(store, user), new JsonSerializerOptions(JsonSerializerDefaults.Web));
    Assert(!collisionPayload.GetProperty("items")[0].GetProperty("openable").GetBoolean()
        && !collisionPayload.GetProperty("items")[1].GetProperty("openable").GetBoolean()
        && PhoneBoxBridge.Open(store, user, PhoneBoxBridge.Slot(sameSlot[0].Id)) is null, "collisions fail closed");

    var settingsPath = Path.Combine(root, "phonebox.json");
    File.WriteAllText(settingsPath, JsonSerializer.Serialize(new
    {
        ownerId=user, webhookUrl="https://10.77.0.42:18443/api/push/household-news",
        webhookToken=new string('x',40), certificateSha256=new string('a',64),
    }));
    var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["News:PhoneBoxConfigPath"] = settingsPath }).Build();
    Assert(PhoneBoxSettings.Load(config)?.OwnerId == user, "valid private settings");
    File.WriteAllText(settingsPath, "{}");
    Assert(PhoneBoxSettings.Load(config) is null, "invalid settings fail closed");
    Console.WriteLine("PhoneBox: chronological gaming scope, user isolation, read/open and safe settings passed.");

    var coverStore = new NewsStore(Path.Combine(root, "covers.db"));
    var coverSource = new NewsSource("cover-fixture", "rss", "Cover Fixture", "https://insider-gaming.com/feed/", null);
    var coverSources = new[] { coverSource };
    coverStore.Initialize(coverSources);
    var coverItems = new[]
    {
        new Article("c1", "cover-fixture", "Cover Fixture", "rss", "Newest missing", "https://insider-gaming.com/story-1/", now),
        new Article("c2", "cover-fixture", "Cover Fixture", "rss", "Second missing", "https://insider-gaming.com/story-2/", now - 1),
        new Article("c3", "cover-fixture", "Cover Fixture", "rss", "Third missing", "https://insider-gaming.com/story-3/", now - 2),
        new Article("c4", "cover-fixture", "Cover Fixture", "rss", "Already covered", "https://insider-gaming.com/story-4/", now - 3,
            "https://insider-gaming.com/wp-content/uploads/existing.jpg"),
    };
    coverStore.Finish("cover-fixture", coverItems, check, null);
    using (var blockedArtwork = new ArticleArtwork(coverStore,
        new FixedHttpClientFactory(new FixedResponseHandler(new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden)))))
    {
        var deniedImage = await blockedArtwork.Get(user, "c4", CancellationToken.None);
        Assert(deniedImage is Microsoft.AspNetCore.Http.IStatusCodeHttpResult { StatusCode: 404 },
            "publisher image denial fails closed as a missing image, not a browser-facing 403");
    }
    Assert(coverStore.PublisherCoverCandidates(["cover-fixture"], 2).Select(item => item.Id).SequenceEqual(["c1", "c2"]),
        "cover backfill picks the newest missing covers per source");
    var coverFixture = new PublisherCoverFixture();
    using var coverHttp = new HttpClient(coverFixture);
    var coverReader = new FeedReader(coverHttp, coverStore);
    var coverCatalog = new Catalog(coverSources, false, "");
    await coverReader.FillPublisherArchive(coverCatalog, CancellationToken.None);
    using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(root, "covers.db")}"))
    {
        db.Open();
        using var inspect = db.CreateCommand();
        inspect.CommandText = "SELECT image_url FROM articles WHERE id IN ('c1','c2','c3','c4') ORDER BY id";
        var covers = new List<string?>();
        using var coverRows = inspect.ExecuteReader();
        while (coverRows.Read()) covers.Add(coverRows.IsDBNull(0) ? null : coverRows.GetString(0));
        Assert(covers.SequenceEqual([
            "https://insider-gaming.com/wp-content/uploads/c1.jpg",
            "https://insider-gaming.com/wp-content/uploads/c2.jpg",
            null,
            "https://insider-gaming.com/wp-content/uploads/existing.jpg"]), "publisher archive repair fills only missing covers");
    }
    Assert(coverFixture.Requested.Count == 3 && coverFixture.Requested.All(url => !url.Contains("story-4/")),
        "cover repair requests only articles without a cover");
    await coverReader.FillPublisherArchive(coverCatalog, CancellationToken.None);
    Assert(coverFixture.Requested.Count == 3, "failed cover lookups back off without repeating requests");
    Console.WriteLine("News: publisher cover repair fills missing archive images passed.");

    var catalogPath = Path.Combine(root, "catalog.json");
    File.WriteAllText(catalogPath, """
        [{"id":"steam-blog","kind":"rss","name":"Noticias de Steam",
          "url":"https://store.steampowered.com/feeds/news/app/593110/?l=spanish&cc=ES"}]
        """);
    var catalogConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["News:CatalogPath"] = catalogPath }).Build();
    var steamBlog = Catalog.Load(catalogConfig).Sources.Single();
    Assert(steamBlog.Edition == EditionName.Main, "Steam news belongs in Games and technology");

    using var http = new HttpClient(new SteamBlogFixture());
    var result = await new FeedReader(http, store).Read(steamBlog, check, CancellationToken.None);
    var announcement = result.Items.Single();
    Assert(announcement.SourceId == steamBlog.Id && announcement.Title == "¡Comienza el festival de Steam!"
        && announcement.Url == "https://store.steampowered.com/news/app/593110/view/123"
        && announcement.ImageUrl == "https://clan.fastly.steamstatic.com/images/27766192/festival.jpg",
        "official Spanish Steam RSS resolves the headline, article link and image");
    Console.WriteLine("Steam News: official Spanish RSS catalog and image passed.");
}
finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(root, true); }

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class PublisherCoverFixture : HttpMessageHandler
{
    public List<string> Requested { get; } = [];
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requested.Add(request.RequestUri!.AbsoluteUri);
        var id = "c" + request.RequestUri.AbsolutePath.Trim('/').Replace("story-", "");
        if (id == "c3")
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        var html = $"<!doctype html><html><head><meta property=\"og:image\" content=\"https://insider-gaming.com/wp-content/uploads/{id}.jpg\"></head><body></body></html>";
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(html, System.Text.Encoding.UTF8, "text/html"),
        });
    }
}

sealed class FixedHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
}

sealed class FixedResponseHandler(HttpResponseMessage response) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(response);
}

sealed class SteamBlogFixture : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri?.AbsoluteUri != "https://store.steampowered.com/feeds/news/app/593110/?l=spanish&cc=ES")
            throw new InvalidOperationException("The Steam blog must use the official Spanish RSS URL.");

        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("""
                <rss version="2.0"><channel><title>Noticias de Steam</title><item>
                  <title>¡Comienza el festival de Steam!</title>
                  <link>https://store.steampowered.com/news/app/593110/view/123</link>
                  <guid>https://store.steampowered.com/news/app/593110/view/123</guid>
                  <pubDate>Fri, 11 Dec 2026 10:00:00 GMT</pubDate>
                  <enclosure url="https://clan.fastly.steamstatic.com/images/27766192/festival.jpg" type="image/jpeg" length="1234"/>
                </item></channel></rss>
                """, System.Text.Encoding.UTF8, "text/xml"),
        });
    }
}

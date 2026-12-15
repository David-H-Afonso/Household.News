using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Household.News;

public sealed record Article(string Id, string SourceId, string Source, string Kind, string Title, string Url,
    long? PublishedAt, string? ImageUrl = null, long? ReadAt = null, long? SavedAt = null,
    string? Interest = null, string? Note = null, string? CoverUrl = null, string? HeroUrl = null,
    string[]? Reasons = null, string? OtherReason = null);
public sealed record ArticlePage(IReadOnlyList<Article> Items, string? Next);
public sealed record ArticleState(long? ReadAt, long? SavedAt, string? Interest, string? Note,
    long? FirstOpenedAt = null, long? LastOpenedAt = null, long? InterestUpdatedAt = null,
    string[]? Reasons = null, string? OtherReason = null);
public sealed record FeedStatus(string Id, string Name, string Kind, string Edition, long? CheckedAt, long? LastSuccessAt, string? Error);
public sealed record PollState(long NextAt, long? CheckedAt, long? LastSuccessAt, string? ETag, string? LastModified, bool RateLimited = false);

public sealed class NewsStore(string path)
{
    private const int PageSize = 40;
    private readonly string _file = Path.GetFullPath(path);

    public void Initialize(IReadOnlyList<NewsSource> sources, Guid? legacyReader = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        using var db = Open();
        using (var wal = db.CreateCommand())
        {
            wal.CommandText = "PRAGMA journal_mode=WAL";
            wal.ExecuteNonQuery();
        }
        using var tx = db.BeginTransaction();
        using var schema = db.CreateCommand();
        schema.Transaction = tx;
        schema.CommandText = """
            CREATE TABLE IF NOT EXISTS sources (
                id TEXT PRIMARY KEY, name TEXT NOT NULL, kind TEXT NOT NULL, active INTEGER NOT NULL,
                next_at INTEGER NOT NULL DEFAULT 0, checked_at INTEGER, last_success_at INTEGER,
                etag TEXT, last_modified TEXT, error TEXT, rate_limited INTEGER NOT NULL DEFAULT 0,
                edition TEXT NOT NULL DEFAULT 'portada'
            );
            CREATE TABLE IF NOT EXISTS articles (
                id TEXT PRIMARY KEY, source_id TEXT NOT NULL REFERENCES sources(id), title TEXT NOT NULL,
                url TEXT NOT NULL, published_at INTEGER, read_at INTEGER, image_url TEXT
            );
            CREATE INDEX IF NOT EXISTS timeline ON articles (COALESCE(published_at, -1) DESC, id DESC);
            CREATE TABLE IF NOT EXISTS article_state (
                user_id TEXT NOT NULL, article_id TEXT NOT NULL REFERENCES articles(id),
                read_at INTEGER, saved_at INTEGER, interest TEXT CHECK (interest IN ('interested', 'not-interested')),
                note TEXT, first_opened_at INTEGER, last_opened_at INTEGER, interest_updated_at INTEGER,
                PRIMARY KEY (user_id, article_id)
            );
            CREATE TABLE IF NOT EXISTS news_metadata (key TEXT PRIMARY KEY, value TEXT NOT NULL);
            """;
        schema.ExecuteNonQuery();

        schema.CommandText = "SELECT count(*) FROM pragma_table_info('articles') WHERE name='image_url'";
        if ((long)schema.ExecuteScalar()! == 0)
        {
            schema.CommandText = """
                ALTER TABLE articles ADD COLUMN image_url TEXT;
                UPDATE sources SET etag=NULL, last_modified=NULL,
                    next_at=CASE WHEN rate_limited THEN next_at ELSE 0 END WHERE kind='rss';
                """;
            schema.ExecuteNonQuery();
        }
        schema.CommandText = "SELECT count(*) FROM pragma_table_info('sources') WHERE name='edition'";
        if ((long)schema.ExecuteScalar()! == 0)
        {
            schema.CommandText = "ALTER TABLE sources ADD COLUMN edition TEXT NOT NULL DEFAULT 'portada'";
            schema.ExecuteNonQuery();
        }
        schema.CommandText = "SELECT count(*) FROM pragma_table_info('article_state') WHERE name='first_opened_at'";
        if ((long)schema.ExecuteScalar()! == 0)
        {
            schema.CommandText = """
                ALTER TABLE article_state ADD COLUMN first_opened_at INTEGER;
                ALTER TABLE article_state ADD COLUMN last_opened_at INTEGER;
                ALTER TABLE article_state ADD COLUMN interest_updated_at INTEGER;
                """;
            schema.ExecuteNonQuery();
        }

        schema.CommandText = "SELECT count(*) FROM pragma_table_info('article_state') WHERE name='interest_reasons'";
        if ((long)schema.ExecuteScalar()! == 0)
        {
            schema.CommandText = """
                ALTER TABLE article_state ADD COLUMN interest_reasons TEXT;
                ALTER TABLE article_state ADD COLUMN interest_other TEXT;
                """;
            schema.ExecuteNonQuery();
        }

        // The old single-reader marks are not assigned to the first person who signs in.
        // Import them once, only when the owner was explicitly configured.
        if (legacyReader is Guid owner)
        {
            schema.CommandText = """
                INSERT OR IGNORE INTO article_state(user_id,article_id,read_at)
                SELECT $owner,id,read_at FROM articles WHERE read_at IS NOT NULL
                    AND NOT EXISTS (SELECT 1 FROM news_metadata WHERE key='legacy-reader');
                INSERT OR IGNORE INTO news_metadata(key,value) VALUES ('legacy-reader',$owner);
                """;
            schema.Parameters.AddWithValue("$owner", owner.ToString("D"));
            schema.ExecuteNonQuery();
        }

        using var disable = db.CreateCommand();
        disable.Transaction = tx;
        disable.CommandText = "UPDATE sources SET active=0";
        disable.ExecuteNonQuery();

        foreach (var source in sources)
        {
            using var upsert = db.CreateCommand();
            upsert.Transaction = tx;
            upsert.CommandText = """
                INSERT INTO sources(id,name,kind,active,edition) VALUES($id,$name,$kind,1,$edition)
                ON CONFLICT(id) DO UPDATE SET name=excluded.name,kind=excluded.kind,active=1,edition=excluded.edition
                """;
            upsert.Parameters.AddWithValue("$id", source.Id);
            upsert.Parameters.AddWithValue("$name", source.Name);
            upsert.Parameters.AddWithValue("$kind", source.Kind);
            upsert.Parameters.AddWithValue("$edition", source.Edition);
            upsert.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public bool Check()
    {
        try
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM sources WHERE active=1";
            return (long)cmd.ExecuteScalar()! > 0;
        }
        catch (SqliteException) { return false; }
    }

    public IDictionary<string, PollState> PollStates()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id,next_at,checked_at,last_success_at,etag,last_modified,rate_limited FROM sources WHERE active=1";
        using var rows = cmd.ExecuteReader();
        var result = new Dictionary<string, PollState>();
        while (rows.Read())
            result[rows.GetString(0)] = new PollState(rows.GetInt64(1), Number(rows, 2), Number(rows, 3), Text(rows, 4), Text(rows, 5), rows.GetBoolean(6));
        return result;
    }

    public IReadOnlyList<FeedStatus> Sources()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id,name,kind,edition,checked_at,last_success_at,error FROM sources WHERE active=1 ORDER BY kind,name";
        using var rows = cmd.ExecuteReader();
        var result = new List<FeedStatus>();
        while (rows.Read())
            result.Add(new FeedStatus(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetString(3),
                Number(rows, 4), Number(rows, 5), Text(rows, 6)));
        return result;
    }

    internal IReadOnlyDictionary<string, string> NintendoCovers()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id,image_url FROM articles WHERE source_id=$source AND image_url IS NOT NULL";
        cmd.Parameters.AddWithValue("$source", NintenderosImages.SourceId);
        using var rows = cmd.ExecuteReader();
        var result = new Dictionary<string, string>();
        while (rows.Read())
        {
            var image = rows.GetString(1);
            if (NintenderosImages.IsCover(image)) result.Add(rows.GetString(0), image);
        }
        return result;
    }

    internal IReadOnlyList<(string Id, string Url)> NintendoCoverCandidates()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id,url,image_url FROM articles WHERE source_id=$source ORDER BY published_at DESC LIMIT 30
            """;
        cmd.Parameters.AddWithValue("$source", NintenderosImages.SourceId);
        using var rows = cmd.ExecuteReader();
        var result = new List<(string, string)>();
        while (rows.Read())
            if (!NintenderosImages.IsCover(Text(rows, 2))) result.Add((rows.GetString(0), rows.GetString(1)));
        return result;
    }

    internal void SetNintendoCover(string article, string image)
    {
        if (!NintenderosImages.IsCover(image)) return;
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE articles SET image_url=$image WHERE id=$id AND source_id=$source";
        cmd.Parameters.AddWithValue("$id", article);
        cmd.Parameters.AddWithValue("$source", NintenderosImages.SourceId);
        cmd.Parameters.AddWithValue("$image", image);
        cmd.ExecuteNonQuery();
    }

    public void Finish(string source, IReadOnlyList<Article> items, PollState poll, string? error)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        WriteArticles(db, tx, source, items, refresh: true);

        using var update = db.CreateCommand();
        update.Transaction = tx;
        update.CommandText = """
            UPDATE sources SET next_at=$next,checked_at=$checked,last_success_at=$success,
                etag=$etag,last_modified=$modified,error=$error,rate_limited=$limited WHERE id=$id
            """;
        update.Parameters.AddWithValue("$next", poll.NextAt);
        update.Parameters.AddWithValue("$checked", Value(poll.CheckedAt));
        update.Parameters.AddWithValue("$success", Value(poll.LastSuccessAt));
        update.Parameters.AddWithValue("$etag", Value(poll.ETag));
        update.Parameters.AddWithValue("$modified", Value(poll.LastModified));
        update.Parameters.AddWithValue("$error", Value(error));
        update.Parameters.AddWithValue("$limited", poll.RateLimited);
        update.Parameters.AddWithValue("$id", source);
        update.ExecuteNonQuery();
        tx.Commit();
    }

    public int ImportSnapshot(string source, IReadOnlyList<Article> items)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var known = db.CreateCommand();
        known.Transaction = tx;
        known.CommandText = "SELECT count(*) FROM sources WHERE id=$id AND active=1 AND kind='rss'";
        known.Parameters.AddWithValue("$id", source);
        if ((long)known.ExecuteScalar()! != 1) throw new InvalidOperationException("Activa la fuente RSS antes de importar.");
        var inserted = WriteArticles(db, tx, source, items, refresh: false);
        tx.Commit();
        return inserted;
    }

    private static int WriteArticles(SqliteConnection db, SqliteTransaction tx, string source,
        IReadOnlyList<Article> items, bool refresh)
    {
        var written = 0;
        const string insert = """
            INSERT INTO articles(id,source_id,title,url,published_at,image_url) VALUES($id,$source,$title,$url,$published,$image)
            ON CONFLICT(id)
            """;
        var conflict = refresh ? """
            DO UPDATE SET title=excluded.title,url=excluded.url,
                published_at=COALESCE(excluded.published_at,articles.published_at),
                image_url=COALESCE(excluded.image_url,articles.image_url)
            WHERE articles.title IS NOT excluded.title OR articles.url IS NOT excluded.url
                OR (excluded.published_at IS NOT NULL AND articles.published_at IS NOT excluded.published_at)
                OR (excluded.image_url IS NOT NULL AND articles.image_url IS NOT excluded.image_url)
            """ : "DO NOTHING";
        foreach (var item in items)
        {
            using var upsert = db.CreateCommand();
            upsert.Transaction = tx;
            upsert.CommandText = insert + " " + conflict;
            upsert.Parameters.AddWithValue("$id", item.Id);
            upsert.Parameters.AddWithValue("$source", source);
            upsert.Parameters.AddWithValue("$title", item.Title);
            upsert.Parameters.AddWithValue("$url", item.Url);
            upsert.Parameters.AddWithValue("$published", Value(item.PublishedAt));
            upsert.Parameters.AddWithValue("$image", Value(item.ImageUrl));
            written += upsert.ExecuteNonQuery();
        }
        return written;
    }

    public ArticlePage List(Guid user, string edition, bool unread, string? before, bool includeDismissed = false, int pageSize = PageSize)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT a.id,a.source_id,s.name,s.kind,a.title,a.url,a.published_at,a.image_url,
                state.read_at,state.saved_at,state.interest,state.note,state.interest_reasons,state.interest_other
            FROM articles a JOIN sources s ON s.id=a.source_id
            LEFT JOIN article_state state ON state.article_id=a.id AND state.user_id=$user WHERE s.active=1 AND s.edition=$edition
            AND ($unread=0 OR state.read_at IS NULL)
            AND ($includeDismissed=1 OR state.interest IS NULL OR state.interest <> 'not-interested')
            AND ($before IS NULL OR (COALESCE(a.published_at,-1), a.id) <
                (SELECT COALESCE(prior.published_at,-1), prior.id FROM articles prior
                    JOIN sources previous ON previous.id=prior.source_id WHERE prior.id=$before AND previous.edition=$edition))
            ORDER BY COALESCE(a.published_at,-1) DESC, a.id DESC LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$user", user.ToString("D"));
        cmd.Parameters.AddWithValue("$edition", edition);
        cmd.Parameters.AddWithValue("$unread", unread ? 1 : 0);
        cmd.Parameters.AddWithValue("$includeDismissed", includeDismissed ? 1 : 0);
        cmd.Parameters.AddWithValue("$before", Value(before));
        cmd.Parameters.AddWithValue("$limit", pageSize + 1);
        var items = ReadArticles(cmd);
        return items.Count > pageSize ? new ArticlePage(items.Take(pageSize).ToArray(), items[pageSize - 1].Id) : new ArticlePage(items, null);
    }

    internal List<Article> ReadRanked(Guid user, string[] ids, bool unread, bool includeDismissed, int limit)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT a.id,a.source_id,s.name,s.kind,a.title,a.url,a.published_at,a.image_url,
                state.read_at,state.saved_at,state.interest,state.note,state.interest_reasons,state.interest_other
            FROM json_each($ids) ranked JOIN articles a ON a.id=ranked.value
            JOIN sources s ON s.id=a.source_id AND s.active=1
            LEFT JOIN article_state state ON state.article_id=a.id AND state.user_id=$user
            WHERE ($unread=0 OR state.read_at IS NULL)
            AND ($includeDismissed=1 OR state.interest IS NULL OR state.interest <> 'not-interested')
            ORDER BY ranked.key LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$ids", JsonSerializer.Serialize(ids));
        cmd.Parameters.AddWithValue("$user", user.ToString("D"));
        cmd.Parameters.AddWithValue("$unread", unread ? 1 : 0);
        cmd.Parameters.AddWithValue("$includeDismissed", includeDismissed ? 1 : 0);
        cmd.Parameters.AddWithValue("$limit", limit);
        return ReadArticles(cmd);
    }

    private static List<Article> ReadArticles(SqliteCommand cmd)
    {
        using var rows = cmd.ExecuteReader();
        var items = new List<Article>();
        while (rows.Read())
            items.Add(new Article(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetString(3),
                rows.GetString(4), rows.GetString(5), Number(rows, 6), Text(rows, 7), Number(rows, 8),
                Number(rows, 9), Text(rows, 10), Text(rows, 11),
                Reasons: ReadReasons(rows, 12), OtherReason: Text(rows, 13)));
        return items;
    }

    public ArticleState? SetRead(Guid user, string id, bool read) => WriteState(user, id, "reading", read: read);
    public ArticleState? RecordOpen(Guid user, string id) => WriteState(user, id, "opening", read: true);
    public ArticleState? SetSaved(Guid user, string id, bool saved) => WriteState(user, id, "saved", saved: saved);
    public ArticleState? SetInterest(Guid user, string id, string? interest) =>
        WriteState(user, id, "interest", read: interest is not null, interest: interest);
    public ArticleState? SetNote(Guid user, string id, string? note) => WriteState(user, id, "note", note: note);

    public ArticleState? GetState(Guid user, string id)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT s.read_at,s.saved_at,s.interest,s.note,s.first_opened_at,s.last_opened_at,
                s.interest_updated_at,s.interest_reasons,s.interest_other
            FROM articles a LEFT JOIN article_state s ON s.article_id=a.id AND s.user_id=$user WHERE a.id=$id
            """;
        cmd.Parameters.AddWithValue("$user", user.ToString("D"));
        cmd.Parameters.AddWithValue("$id", id);
        using var row = cmd.ExecuteReader();
        return ReadState(row);
    }

    public ArticleState? SetReasons(Guid user, string id, string[] reasons, string? other)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE article_state SET interest_reasons=$reasons, interest_other=$other
            WHERE user_id=$user AND article_id=$id AND interest='not-interested'
            RETURNING read_at,saved_at,interest,note,first_opened_at,last_opened_at,interest_updated_at,interest_reasons,interest_other
            """;
        cmd.Parameters.AddWithValue("$user", user.ToString("D"));
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$reasons", JsonSerializer.Serialize(reasons));
        cmd.Parameters.AddWithValue("$other", Value(other));
        using var row = cmd.ExecuteReader();
        return ReadState(row);
    }

    private ArticleState? WriteState(Guid user, string id, string field, bool read = false, bool saved = false,
        string? interest = null, string? note = null)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO article_state(user_id,article_id,read_at,saved_at,interest,note,first_opened_at,last_opened_at,interest_updated_at)
            SELECT $user,a.id,$read,$saved,$interest,$note,$opened,$opened,$interestAt FROM articles a WHERE a.id=$id
            ON CONFLICT(user_id,article_id) DO UPDATE SET
                read_at=CASE WHEN $field='interest' THEN COALESCE(article_state.read_at,excluded.read_at)
                    WHEN $field NOT IN ('reading','opening') THEN article_state.read_at
                    WHEN excluded.read_at IS NULL THEN NULL ELSE COALESCE(article_state.read_at,excluded.read_at) END,
                saved_at=CASE WHEN $field='saved' AND excluded.saved_at IS NULL THEN NULL
                    ELSE COALESCE(article_state.saved_at,excluded.saved_at) END,
                interest=CASE WHEN $field='interest' THEN excluded.interest ELSE article_state.interest END,
                interest_reasons=CASE WHEN $field='interest' AND excluded.interest IS NOT 'not-interested'
                    THEN NULL ELSE article_state.interest_reasons END,
                interest_other=CASE WHEN $field='interest' AND excluded.interest IS NOT 'not-interested'
                    THEN NULL ELSE article_state.interest_other END,
                note=CASE WHEN $field='note' THEN excluded.note ELSE article_state.note END,
                first_opened_at=COALESCE(article_state.first_opened_at,excluded.first_opened_at),
                last_opened_at=COALESCE(excluded.last_opened_at,article_state.last_opened_at),
                interest_updated_at=CASE WHEN $field='interest' AND article_state.interest IS NOT excluded.interest
                    THEN excluded.interest_updated_at ELSE article_state.interest_updated_at END
            RETURNING read_at,saved_at,interest,note,first_opened_at,last_opened_at,interest_updated_at,interest_reasons,interest_other
            """;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        cmd.Parameters.AddWithValue("$user", user.ToString("D"));
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$field", field);
        cmd.Parameters.AddWithValue("$read", Value(read ? now : (long?)null));
        cmd.Parameters.AddWithValue("$saved", Value(saved || interest is not null || note is not null ? now : (long?)null));
        cmd.Parameters.AddWithValue("$interest", Value(interest));
        cmd.Parameters.AddWithValue("$note", Value(note));
        cmd.Parameters.AddWithValue("$opened", Value(field == "opening" ? now : (long?)null));
        cmd.Parameters.AddWithValue("$interestAt", Value(field == "interest" ? now : (long?)null));
        using var row = cmd.ExecuteReader();
        return ReadState(row);
    }

    private static ArticleState? ReadState(SqliteDataReader row) =>
        row.Read() ? new ArticleState(Number(row, 0), Number(row, 1), Text(row, 2), Text(row, 3),
            Number(row, 4), Number(row, 5), Number(row, 6), ReadReasons(row, 7), Text(row, 8)) : null;

    private static string[]? ReadReasons(SqliteDataReader row, int field) =>
        Text(row, field) is { } json ? JsonSerializer.Deserialize<string[]>(json) : null;

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _file,
            ForeignKeys = true,
            DefaultTimeout = 5,
        }.ToString());
        db.Open();
        return db;
    }

    private static object Value(object? value) => value ?? DBNull.Value;
    private static long? Number(SqliteDataReader row, int field) => row.IsDBNull(field) ? null : row.GetInt64(field);
    private static string? Text(SqliteDataReader row, int field) => row.IsDBNull(field) ? null : row.GetString(field);
}

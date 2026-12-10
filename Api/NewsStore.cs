using Microsoft.Data.Sqlite;

namespace Household.News;

public sealed record Article(string Id, string SourceId, string Source, string Kind, string Title, string Url,
    long? PublishedAt, long? ReadAt);
public sealed record ArticlePage(IReadOnlyList<Article> Items, string? Next);
public sealed record FeedStatus(string Id, string Name, string Kind, long? CheckedAt, long? LastSuccessAt, string? Error);
public sealed record PollState(long NextAt, long? CheckedAt, long? LastSuccessAt, string? ETag, string? LastModified, bool RateLimited = false);

public sealed class NewsStore(string path)
{
    private const int PageSize = 40;
    private readonly string _file = Path.GetFullPath(path);

    public void Initialize(IReadOnlyList<NewsSource> sources)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        using var db = Open();
        using var schema = db.CreateCommand();
        schema.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS sources (
                id TEXT PRIMARY KEY, name TEXT NOT NULL, kind TEXT NOT NULL, active INTEGER NOT NULL,
                next_at INTEGER NOT NULL DEFAULT 0, checked_at INTEGER, last_success_at INTEGER,
                etag TEXT, last_modified TEXT, error TEXT, rate_limited INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS articles (
                id TEXT PRIMARY KEY, source_id TEXT NOT NULL REFERENCES sources(id), title TEXT NOT NULL,
                url TEXT NOT NULL, published_at INTEGER, read_at INTEGER
            );
            CREATE INDEX IF NOT EXISTS timeline ON articles (COALESCE(published_at, -1) DESC, id DESC);
            """;
        schema.ExecuteNonQuery();

        using var tx = db.BeginTransaction();
        using var disable = db.CreateCommand();
        disable.Transaction = tx;
        disable.CommandText = "UPDATE sources SET active=0";
        disable.ExecuteNonQuery();

        foreach (var source in sources)
        {
            using var upsert = db.CreateCommand();
            upsert.Transaction = tx;
            upsert.CommandText = """
                INSERT INTO sources(id,name,kind,active) VALUES($id,$name,$kind,1)
                ON CONFLICT(id) DO UPDATE SET name=excluded.name,kind=excluded.kind,active=1
                """;
            upsert.Parameters.AddWithValue("$id", source.Id);
            upsert.Parameters.AddWithValue("$name", source.Name);
            upsert.Parameters.AddWithValue("$kind", source.Kind);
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
        cmd.CommandText = "SELECT id,name,kind,checked_at,last_success_at,error FROM sources WHERE active=1 ORDER BY kind,name";
        using var rows = cmd.ExecuteReader();
        var result = new List<FeedStatus>();
        while (rows.Read())
            result.Add(new FeedStatus(rows.GetString(0), rows.GetString(1), rows.GetString(2), Number(rows, 3), Number(rows, 4), Text(rows, 5)));
        return result;
    }

    public void Finish(string source, IReadOnlyList<Article> items, PollState poll, string? error)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        foreach (var item in items)
        {
            using var upsert = db.CreateCommand();
            upsert.Transaction = tx;
            upsert.CommandText = """
                INSERT INTO articles(id,source_id,title,url,published_at) VALUES($id,$source,$title,$url,$published)
                ON CONFLICT(id) DO UPDATE SET title=excluded.title,url=excluded.url,
                    published_at=COALESCE(excluded.published_at,articles.published_at)
                """;
            upsert.Parameters.AddWithValue("$id", item.Id);
            upsert.Parameters.AddWithValue("$source", source);
            upsert.Parameters.AddWithValue("$title", item.Title);
            upsert.Parameters.AddWithValue("$url", item.Url);
            upsert.Parameters.AddWithValue("$published", Value(item.PublishedAt));
            upsert.ExecuteNonQuery();
        }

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

    public ArticlePage List(bool unread, string? before)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT a.id,a.source_id,s.name,s.kind,a.title,a.url,a.published_at,a.read_at
            FROM articles a JOIN sources s ON s.id=a.source_id WHERE s.active=1
            AND ($unread=0 OR a.read_at IS NULL)
            AND ($before IS NULL OR (COALESCE(a.published_at,-1), a.id) <
                (SELECT COALESCE(published_at,-1), id FROM articles WHERE id=$before))
            ORDER BY COALESCE(a.published_at,-1) DESC, a.id DESC LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$unread", unread ? 1 : 0);
        cmd.Parameters.AddWithValue("$before", Value(before));
        cmd.Parameters.AddWithValue("$limit", PageSize + 1);
        using var rows = cmd.ExecuteReader();
        var items = new List<Article>();
        while (rows.Read())
            items.Add(new Article(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetString(3),
                rows.GetString(4), rows.GetString(5), Number(rows, 6), Number(rows, 7)));
        return items.Count > PageSize ? new ArticlePage(items.Take(PageSize).ToArray(), items[PageSize-1].Id) : new ArticlePage(items, null);
    }

    public bool SetRead(string id, bool read)
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE articles SET read_at=CASE WHEN $read=1 THEN COALESCE(read_at,$at) ELSE NULL END WHERE id=$id";
        cmd.Parameters.AddWithValue("$read", read ? 1 : 0);
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() == 1;
    }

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

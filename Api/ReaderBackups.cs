using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace Household.News;

public sealed record BackupArticle(string Id, ArticleState State);
public sealed record ReaderBackup(int Version, GameProfile Games, SourceProfile Sources, BackupArticle[] Articles);
public sealed record BackupChunk(Guid Upload, int Index, string Data, bool Last);

public sealed class ReaderBackups(NewsStore store, ReaderProfiles profiles) : IDisposable
{
    private const int MaxBytes = 8 * 1024 * 1024;
    private readonly MemoryCache uploads = new(new MemoryCacheOptions { SizeLimit = 8 });
    private readonly object gate = new();

    public ReaderBackup Export(Guid user) => store.ReadBackup(user, profiles.Games(user), profiles.Sources(user));

    public IResult Import(Guid user, BackupChunk chunk)
    {
        // 4 KiB of bytes per request keeps the JSON within the existing proxy limit.
        if (chunk is not { Upload: var upload, Index: >= 0, Data.Length: > 0 and <= 5500 } || upload == Guid.Empty)
            return Results.BadRequest();
        Span<byte> bytes = stackalloc byte[4096];
        if (!Convert.TryFromBase64String(chunk.Data, bytes, out var length) || length == 0) return Results.BadRequest();
        ReaderBackup? backup;
        lock (gate)
        {
            if (chunk.Index == 0)
                uploads.Set(user, new Upload(upload), new MemoryCacheEntryOptions().SetSize(1)
                    .SetSlidingExpiration(TimeSpan.FromMinutes(3))
                    .RegisterPostEvictionCallback((_, value, _, _) => ((Upload)value!).Stream.Dispose()));
            if (!uploads.TryGetValue<Upload>(user, out var pending) || pending is null ||
                pending.Id != upload || pending.Index != chunk.Index)
                return Results.Conflict();
            if (pending.Stream.Length + length > MaxBytes)
            {
                uploads.Remove(user);
                return Results.StatusCode(413);
            }
            pending.Stream.Write(bytes[..length]);
            pending.Index++;
            if (!chunk.Last) return Results.Ok(new { saved = false });
            try
            {
                pending.Stream.Position = 0;
                backup = JsonSerializer.Deserialize<ReaderBackup>(pending.Stream, ReaderProfiles.Json);
            }
            catch (JsonException) { return Results.BadRequest(); }
            finally { uploads.Remove(user); }
        }

        if (backup is not { Version: 1, Games: not null, Sources: not null, Articles: not null } ||
            !profiles.Valid(backup.Games, backup: true) || !profiles.Valid(backup.Sources, backup: true) ||
            !backup.Articles.All(ValidArticle) || backup.Articles.Select(a => a.Id).Distinct().Count() != backup.Articles.Length)
            return Results.BadRequest();
        var restored = store.RestoreBackup(user, backup);
        return Results.Ok(new { saved = true, restored, pending = backup.Articles.Length - restored });
    }

    private static bool ValidArticle(BackupArticle? entry) =>
        entry is { Id: { Length: 64 } id, State: { } state } &&
        id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f') &&
        state.Interest is null or "interested" or "not-interested" &&
        ValidText(state.Note, 1000) && ValidText(state.OtherReason, 500) &&
        ValidReasons(state.Reasons, state.OtherReason) &&
        ValidDate(state.ReadAt) && ValidDate(state.SavedAt) && ValidDate(state.FirstOpenedAt) &&
        ValidDate(state.LastOpenedAt) && ValidDate(state.InterestUpdatedAt);

    internal static bool ValidReasons(string[]? reasons, string? other) =>
        (reasons is null || reasons is { Length: <= 9 } && reasons.All(reason => reason is
            "duplicate" or "game" or "topic" or "filler" or "clickbait" or "irrelevant" or "old" or "source" or "other")) &&
        (other is null || reasons?.Contains("other") == true);

    private static bool ValidDate(long? date) => date is null or (>= 0 and <= 253402300799);
    internal static bool ValidText(string? value, int max) => value is null || value.Length <= max &&
        !value.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'));

    public void Dispose() => uploads.Dispose();

    private sealed class Upload(Guid id)
    {
        public Guid Id { get; } = id;
        public MemoryStream Stream { get; } = new();
        public int Index { get; set; }
    }
}

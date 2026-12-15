namespace Household.News;

public sealed class PersonalArtwork(NewsStore store, IHttpClientFactory clients) : IDisposable
{
    private readonly SemaphoreSlim capacity = new(6);

    public async Task<IResult> Get(Guid user, string id, CancellationToken token)
    {
        var uri = PublicFeedHttp.Address(store.PersonalCover(user, id));
        if (uri is null) return Results.NotFound();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            await capacity.WaitAsync(budget.Token);
            try
            {
                using var client = clients.CreateClient(PublicFeedHttp.Client);
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                using var response = await PublicFeedHttp.Get(client, request, budget.Token);
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > FeedReader.MaxBytes)
                    return Results.NotFound();
                await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
                using var output = new MemoryStream();
                var block = new byte[16384];
                int count;
                while ((count = await stream.ReadAsync(block, budget.Token)) > 0)
                {
                    if (output.Length + count > FeedReader.MaxBytes) return Results.NotFound();
                    output.Write(block, 0, count);
                }
                var bytes = output.ToArray();
                return Mime(bytes) is string mime ? Results.Bytes(bytes, mime) : Results.NotFound();
            }
            finally { capacity.Release(); }
        }
        catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException)
        {
            return Results.NotFound();
        }
    }

    private static string? Mime(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith(new byte[] { 0xff, 0xd8, 0xff })) return "image/jpeg";
        if (data.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a })) return "image/png";
        if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8)) return "image/gif";
        if (data.Length >= 12 && data.StartsWith("RIFF"u8) && data[8..].StartsWith("WEBP"u8)) return "image/webp";
        if (data.Length >= 12 && (data[4..12].SequenceEqual("ftypavif"u8) || data[4..12].SequenceEqual("ftypavis"u8))) return "image/avif";
        return null;
    }

    public void Dispose() => capacity.Dispose();
}

using System.Net;
using System.Net.Http.Headers;

namespace Household.News;

public sealed class HouseholdSession(HttpClient client, IConfiguration config)
{
    private readonly Uri _endpoint = SessionEndpoint(config["News:HouseholdSessionUrl"]);

    public async ValueTask<object?> Require(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var http = invocation.HttpContext;
        if (!AuthenticationHeaderValue.TryParse(http.Request.Headers.Authorization.ToString(), out var header)
            || !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || header.Parameter is not { Length: > 0 and <= 4096 })
            return Results.Unauthorized();

        SessionAccount? account;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _endpoint);
            request.Headers.Authorization = header;
            using var response = await client.SendAsync(request, http.RequestAborted);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return Results.StatusCode((int)response.StatusCode);
            if (!response.IsSuccessStatusCode) return Unavailable();
            account = await response.Content.ReadFromJsonAsync<SessionAccount>(http.RequestAborted);
        }
        catch (Exception error) when (!http.RequestAborted.IsCancellationRequested && error is
            HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            return Unavailable();
        }

        if (account is not { RequiresPasswordChange: not null } || account.UserId == Guid.Empty)
            return Unavailable();
        if (account.RequiresPasswordChange == true)
            return Results.Json(new { code = "password_change_required" }, statusCode: 403);

        http.Items[typeof(HouseholdSession)] = account.UserId;
        return await next(invocation);
    }

    public static Guid UserId(HttpContext http) => (Guid)http.Items[typeof(HouseholdSession)]!;

    public static Uri SessionEndpoint(string? address)
    {
        if (Uri.TryCreate(address ?? "http://household-api:8080/auth/me", UriKind.Absolute, out var uri)
            && uri.Scheme is "https" or "http" && uri.UserInfo.Length == 0
            && uri.AbsolutePath == "/auth/me" && uri.Query.Length == 0 && uri.Fragment.Length == 0)
            return uri;
        throw new InvalidOperationException("News:HouseholdSessionUrl debe apuntar a /auth/me de Household.");
    }

    private static IResult Unavailable() => Results.Json(new { code = "household_session_unavailable" }, statusCode: 503);

    private sealed record SessionAccount(Guid UserId, bool? RequiresPasswordChange);
}

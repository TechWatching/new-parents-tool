using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LittleSips.Core;

namespace LittleSips.Services;

public sealed class SupabaseGateway(
    HttpClient httpClient,
    SupabaseOptions options,
    AuthSessionStore sessionStore)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsConfigured => options.IsConfigured;

    public async Task SendMagicLinkAsync(string email, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(64));
        var challenge = Base64Url(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(verifier)));
        await sessionStore.SetPkceVerifierAsync(verifier);
        var redirect = Uri.EscapeDataString("littlesips://auth-callback");
        using var request = CreateRequest(HttpMethod.Post, $"/auth/v1/otp?redirect_to={redirect}");
        request.Content = JsonContent.Create(new
        {
            email,
            create_user = true,
            code_challenge = challenge,
            code_challenge_method = "s256",
        });
        using var response = await SendAsync(request, cancellationToken);
    }

    public async Task<AuthSession> CompleteMagicLinkAsync(
        Uri callback,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        var values = ParseParameters(callback.Query.TrimStart('?'));
        if (!values.TryGetValue("code", out var code))
        {
            throw new InvalidOperationException("The sign-in link did not contain an authorization code.");
        }

        var verifier = await sessionStore.GetPkceVerifierAsync();
        if (string.IsNullOrWhiteSpace(verifier))
        {
            throw new InvalidOperationException("This sign-in was not initiated on this device.");
        }

        using var request = CreateRequest(HttpMethod.Post, "/auth/v1/token?grant_type=pkce");
        request.Content = JsonContent.Create(new
        {
            auth_code = code,
            code_verifier = verifier,
        });
        using var response = await SendAsync(request, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Supabase returned an empty session.");
        sessionStore.ClearPkceVerifier();
        return new(
            payload.AccessToken,
            payload.RefreshToken,
            payload.User.Id,
            DateTimeOffset.UtcNow.AddSeconds(payload.ExpiresIn));
    }

    public async Task<AuthSession> RefreshAsync(
        AuthSession session,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var request = CreateRequest(HttpMethod.Post, "/auth/v1/token?grant_type=refresh_token");
        request.Content = JsonContent.Create(new { refresh_token = session.RefreshToken });
        using var response = await SendAsync(request, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Supabase returned an empty session.");
        return new(
            payload.AccessToken,
            payload.RefreshToken,
            payload.User.Id,
            DateTimeOffset.UtcNow.AddSeconds(payload.ExpiresIn));
    }

    public async Task<AppData> PullAsync(AuthSession session, CancellationToken cancellationToken = default)
    {
        var feedsTask = GetRowsAsync<FeedRow>("/rest/v1/feeds?select=*", session, cancellationToken);
        var weightsTask = GetRowsAsync<WeightRow>("/rest/v1/weights?select=*", session, cancellationToken);
        await Task.WhenAll(feedsTask, weightsTask);
        return new(
            feedsTask.Result.Select(item => item.ToModel()).ToArray(),
            weightsTask.Result.Select(item => item.ToModel()).ToArray());
    }

    public async Task PushAsync(
        AuthSession session,
        AppData data,
        CancellationToken cancellationToken = default)
    {
        await UpsertAsync(
            "/rest/v1/feeds?on_conflict=id",
            data.Feeds.Select(item => FeedRow.From(session.UserId, item)),
            session,
            cancellationToken);
        await UpsertAsync(
            "/rest/v1/weights?on_conflict=id",
            data.Weights.Select(item => WeightRow.From(session.UserId, item)),
            session,
            cancellationToken);
    }

    public async Task DeleteCloudDataAsync(
        AuthSession session,
        CancellationToken cancellationToken = default)
    {
        var filter = $"?user_id=eq.{session.UserId:D}";
        await DeleteAsync($"/rest/v1/feeds{filter}", session, cancellationToken);
        await DeleteAsync($"/rest/v1/weights{filter}", session, cancellationToken);
    }

    private async Task<IReadOnlyList<T>> GetRowsAsync<T>(
        string path,
        AuthSession session,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, path, session.AccessToken);
        using var response = await SendAsync(request, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T[]>(JsonOptions, cancellationToken) ?? [];
    }

    private async Task UpsertAsync<T>(
        string path,
        IEnumerable<T> rows,
        AuthSession session,
        CancellationToken cancellationToken)
    {
        var values = rows.ToArray();
        if (values.Length == 0)
        {
            return;
        }

        using var request = CreateRequest(HttpMethod.Post, path, session.AccessToken);
        request.Headers.TryAddWithoutValidation("Prefer", "resolution=merge-duplicates");
        request.Content = JsonContent.Create(values, options: JsonOptions);
        using var response = await SendAsync(request, cancellationToken);
    }

    private async Task DeleteAsync(
        string path,
        AuthSession session,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Delete, path, session.AccessToken);
        using var response = await SendAsync(request, cancellationToken);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, string? accessToken = null)
    {
        var request = new HttpRequestMessage(method, new Uri(new Uri(options.Url), path));
        request.Headers.TryAddWithoutValidation("apikey", options.PublishableKey);
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var detail = await response.Content.ReadAsStringAsync(cancellationToken);
        response.Dispose();
        throw new HttpRequestException($"Supabase request failed ({(int)response.StatusCode}): {detail}");
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Supabase is not configured.");
        }
    }

    private static Dictionary<string, string> ParseParameters(string value) =>
        value.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(part => part.Length == 2)
            .ToDictionary(
                part => Uri.UnescapeDataString(part[0]),
                part => Uri.UnescapeDataString(part[1]));

    private static string Base64Url(byte[] value) =>
        Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed record UserResponse([property: JsonPropertyName("id")] Guid Id);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("user")] UserResponse User);

    private sealed record FeedRow(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("user_id")] Guid UserId,
        [property: JsonPropertyName("amount")] int Amount,
        [property: JsonPropertyName("occurred_at")] DateTimeOffset OccurredAt,
        [property: JsonPropertyName("comment")] string Comment,
        [property: JsonPropertyName("updated_at")] DateTimeOffset UpdatedAt,
        [property: JsonPropertyName("deleted_at")] DateTimeOffset? DeletedAt)
    {
        public Feed ToModel() => new(Id, Amount, OccurredAt, Comment, UpdatedAt, DeletedAt);

        public static FeedRow From(Guid userId, Feed item) =>
            new(item.Id, userId, item.Amount, item.OccurredAt, item.Comment, item.UpdatedAt, item.DeletedAt);
    }

    private sealed record WeightRow(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("user_id")] Guid UserId,
        [property: JsonPropertyName("kilograms")] decimal Kilograms,
        [property: JsonPropertyName("occurred_at")] DateTimeOffset OccurredAt,
        [property: JsonPropertyName("updated_at")] DateTimeOffset UpdatedAt,
        [property: JsonPropertyName("deleted_at")] DateTimeOffset? DeletedAt)
    {
        public Weight ToModel() => new(Id, Kilograms, OccurredAt, UpdatedAt, DeletedAt);

        public static WeightRow From(Guid userId, Weight item) =>
            new(item.Id, userId, item.Kilograms, item.OccurredAt, item.UpdatedAt, item.DeletedAt);
    }
}

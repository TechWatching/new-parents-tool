using System.Text.Json;

namespace LittleSips.Services;

public sealed record AuthSession(
    string AccessToken,
    string RefreshToken,
    Guid UserId,
    DateTimeOffset ExpiresAt);

public sealed class AuthSessionStore
{
    private const string SessionKey = "supabase-session";
    private const string PkceVerifierKey = "supabase-pkce-verifier";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AuthSession?> GetAsync()
    {
        var value = await SecureStorage.Default.GetAsync(SessionKey);
        return value is null ? null : JsonSerializer.Deserialize<AuthSession>(value, JsonOptions);
    }

    public Task SetAsync(AuthSession session) =>
        SecureStorage.Default.SetAsync(SessionKey, JsonSerializer.Serialize(session, JsonOptions));

    public void Clear() => SecureStorage.Default.Remove(SessionKey);

    public Task SetPkceVerifierAsync(string verifier) =>
        SecureStorage.Default.SetAsync(PkceVerifierKey, verifier);

    public Task<string?> GetPkceVerifierAsync() =>
        SecureStorage.Default.GetAsync(PkceVerifierKey);

    public void ClearPkceVerifier() => SecureStorage.Default.Remove(PkceVerifierKey);
}

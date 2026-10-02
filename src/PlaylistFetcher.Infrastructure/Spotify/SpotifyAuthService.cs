using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PlaylistFetcher.Core.Settings;
using PlaylistFetcher.Core.Sources;

namespace PlaylistFetcher.Infrastructure.Spotify;

public sealed record SpotifyAccount(string UserId, string? DisplayName);

/// <summary>
/// Authorization Code + PKCE (https://developer.spotify.com/documentation/web-api/tutorials/code-pkce-flow).
/// Les tokens sont stockés chiffrés via <see cref="ISettingsStore"/>.
/// </summary>
public sealed class SpotifyAuthService(
    IHttpClientFactory httpFactory,
    ISettingsStore store,
    IOptions<SpotifyOptions> options,
    TimeProvider time,
    ILogger<SpotifyAuthService> logger)
{
    public const string HttpClientName = "spotify-accounts";
    private const string AuthorizeUrl = "https://accounts.spotify.com/authorize";
    private const string TokenUrl = "https://accounts.spotify.com/api/token";
    private const string MeUrl = "https://api.spotify.com/v1/me";
    private static readonly TimeSpan PendingLoginLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<string, (string Verifier, DateTimeOffset CreatedAt)> _pending = new();
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private sealed record StoredTokens(
        string AccessToken,
        string? RefreshToken,
        DateTimeOffset ExpiresAt,
        string UserId,
        string? DisplayName);

    public string RedirectUri => options.Value.RedirectUri;

    public async Task<string> BuildAuthorizeUrlAsync(CancellationToken ct)
    {
        var clientId = await GetClientIdAsync(ct);
        PurgeExpiredLogins();

        var verifier = RandomNumberGenerator.GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789", 64);
        var state = RandomNumberGenerator.GetHexString(32, lowercase: true);
        _pending[state] = (verifier, time.GetUtcNow());

        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var query = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["response_type"] = "code",
            ["redirect_uri"] = RedirectUri,
            ["code_challenge_method"] = "S256",
            ["code_challenge"] = challenge,
            ["scope"] = options.Value.Scopes,
            ["state"] = state,
        };
        return AuthorizeUrl + "?" + string.Join("&", query.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));
    }

    /// <summary>Traite le callback OAuth : vérifie le state, échange le code, enregistre les tokens.</summary>
    public async Task<SpotifyAccount> CompleteLoginAsync(string? code, string? state, string? error, CancellationToken ct)
    {
        if (error is not null)
            throw new SourceAuthenticationRequiredException($"Autorisation Spotify refusée ({error}).");
        if (state is null || !_pending.TryRemove(state, out var pending) || time.GetUtcNow() - pending.CreatedAt > PendingLoginLifetime)
            throw new SourceAuthenticationRequiredException("Lien d'autorisation expiré ou invalide : relancez la connexion.");
        if (string.IsNullOrEmpty(code))
            throw new SourceAuthenticationRequiredException("Code d'autorisation absent.");

        var clientId = await GetClientIdAsync(ct);
        var token = await RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = clientId,
            ["code_verifier"] = pending.Verifier,
        }, ct);

        var account = await GetAccountFromApiAsync(token.AccessToken, ct);
        await SaveAsync(new StoredTokens(token.AccessToken, token.RefreshToken, token.ExpiresAt, account.UserId, account.DisplayName), ct);
        return account;
    }

    /// <summary>Access token valide, rafraîchi si besoin (ou si <paramref name="forceRefresh"/>).</summary>
    public async Task<string> GetAccessTokenAsync(bool forceRefresh, CancellationToken ct)
    {
        var tokens = await LoadAsync(ct)
            ?? throw new SourceAuthenticationRequiredException("Connectez votre compte Spotify dans les Réglages.");
        if (!forceRefresh && tokens.ExpiresAt - RefreshMargin > time.GetUtcNow())
            return tokens.AccessToken;

        await _refreshLock.WaitAsync(ct);
        try
        {
            // Un autre appel a pu rafraîchir pendant l'attente du verrou.
            var current = await LoadAsync(ct)
                ?? throw new SourceAuthenticationRequiredException("Connectez votre compte Spotify dans les Réglages.");
            if (current.AccessToken != tokens.AccessToken && current.ExpiresAt - RefreshMargin > time.GetUtcNow())
                return current.AccessToken;

            if (current.RefreshToken is null)
                throw await ExpireAsync(ct);

            TokenResponse refreshed;
            try
            {
                refreshed = await RequestTokenAsync(new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = current.RefreshToken,
                    ["client_id"] = await GetClientIdAsync(ct),
                }, ct);
            }
            catch (TokenRequestException ex) when (ex.Status is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            {
                logger.LogWarning("Refresh Spotify refusé : {Body}", ex.Body);
                throw await ExpireAsync(ct);
            }

            // Spotify ne renvoie pas toujours de nouveau refresh token : on garde l'ancien.
            await SaveAsync(current with
            {
                AccessToken = refreshed.AccessToken,
                RefreshToken = refreshed.RefreshToken ?? current.RefreshToken,
                ExpiresAt = refreshed.ExpiresAt,
            }, ct);
            return refreshed.AccessToken;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task<SpotifyAccount?> GetAccountAsync(CancellationToken ct) =>
        await LoadAsync(ct) is { } t ? new SpotifyAccount(t.UserId, t.DisplayName) : null;

    public Task LogoutAsync(CancellationToken ct) =>
        store.SetSecretAsync(SecretNames.SpotifyTokens, null, ct);

    private async Task<SourceAuthenticationRequiredException> ExpireAsync(CancellationToken ct)
    {
        await LogoutAsync(ct);
        return new SourceAuthenticationRequiredException("Autorisation Spotify expirée : reconnectez-vous dans les Réglages.");
    }

    private async Task<string> GetClientIdAsync(CancellationToken ct) =>
        (await store.GetAsync(ct)).SpotifyClientId
        ?? throw new SourceAuthenticationRequiredException("Renseignez le Client ID Spotify dans les Réglages.");

    private void PurgeExpiredLogins()
    {
        var now = time.GetUtcNow();
        foreach (var (state, pending) in _pending)
            if (now - pending.CreatedAt > PendingLoginLifetime)
                _pending.TryRemove(state, out _);
    }

    private async Task<StoredTokens?> LoadAsync(CancellationToken ct)
    {
        var json = await store.GetSecretAsync(SecretNames.SpotifyTokens, ct);
        return json is null ? null : JsonSerializer.Deserialize<StoredTokens>(json);
    }

    private Task SaveAsync(StoredTokens tokens, CancellationToken ct) =>
        store.SetSecretAsync(SecretNames.SpotifyTokens, JsonSerializer.Serialize(tokens), ct);

    private sealed record TokenResponse(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAt);

    private sealed class TokenRequestException(HttpStatusCode status, string body)
        : Exception($"Échec de la requête de token Spotify ({(int)status}).")
    {
        public HttpStatusCode Status { get; } = status;
        public string Body { get; } = body;
    }

    private async Task<TokenResponse> RequestTokenAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        var http = httpFactory.CreateClient(HttpClientName);
        using var response = await http.PostAsync(TokenUrl, new FormUrlEncodedContent(form), ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new TokenRequestException(response.StatusCode, body);

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        return new TokenResponse(
            root.GetProperty("access_token").GetString()!,
            root.TryGetProperty("refresh_token", out var r) ? r.GetString() : null,
            time.GetUtcNow().AddSeconds(root.GetProperty("expires_in").GetInt32()));
    }

    private async Task<SpotifyAccount> GetAccountFromApiAsync(string accessToken, CancellationToken ct)
    {
        var http = httpFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, MeUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = json.RootElement;
        return new SpotifyAccount(
            root.GetProperty("id").GetString()!,
            root.TryGetProperty("display_name", out var d) ? d.GetString() : null);
    }
}

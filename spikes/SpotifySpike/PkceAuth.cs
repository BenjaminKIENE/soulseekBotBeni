using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

namespace SpotifySpike;

public sealed record TokenSet(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAt, string Scope);

/// <summary>
/// Authorization Code + PKCE (https://developer.spotify.com/documentation/web-api/tutorials/code-pkce-flow).
/// Le callback est servi par un TcpListener sur la boucle locale, ce qui évite les ACL http.sys de HttpListener.
/// </summary>
public sealed class PkceAuth(HttpClient http, string clientId, int port)
{
    private const string AuthorizeUrl = "https://accounts.spotify.com/authorize";
    private const string TokenUrl = "https://accounts.spotify.com/api/token";

    public string RedirectUri => $"http://127.0.0.1:{port}/callback";

    public async Task<TokenSet> LoginAsync(string scopes, CancellationToken ct)
    {
        var verifier = RandomString(64);
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var state = RandomString(16);

        var query = HttpUtility.ParseQueryString(string.Empty);
        query["client_id"] = clientId;
        query["response_type"] = "code";
        query["redirect_uri"] = RedirectUri;
        query["code_challenge_method"] = "S256";
        query["code_challenge"] = challenge;
        query["scope"] = scopes;
        query["state"] = state;
        var url = $"{AuthorizeUrl}?{query}";

        using var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();

        Console.WriteLine("Ouverture du navigateur pour l'autorisation Spotify…");
        Console.WriteLine($"Si rien ne s'ouvre : {url}");
        OpenBrowser(url);

        var callback = await WaitForCallbackAsync(listener, state, ct);

        if (callback["error"] is { } error)
            throw new InvalidOperationException($"Autorisation refusée : {error}");
        var code = callback["code"] ?? throw new InvalidOperationException("Code d'autorisation absent.");

        return await RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = clientId,
            ["code_verifier"] = verifier,
        }, previousRefreshToken: null, ct);
    }

    public Task<TokenSet> RefreshAsync(TokenSet current, CancellationToken ct)
    {
        if (current.RefreshToken is null)
            throw new InvalidOperationException("Aucun refresh token : ré-authentification nécessaire.");

        return RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = current.RefreshToken,
            ["client_id"] = clientId,
        }, current.RefreshToken, ct);
    }

    private async Task<TokenSet> RequestTokenAsync(Dictionary<string, string> form, string? previousRefreshToken, CancellationToken ct)
    {
        using var response = await http.PostAsync(TokenUrl, new FormUrlEncodedContent(form), ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Échec token ({(int)response.StatusCode}) : {body}");

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        // Au refresh, Spotify ne renvoie pas toujours de nouveau refresh token : on garde l'ancien.
        var refresh = root.TryGetProperty("refresh_token", out var r) ? r.GetString() : previousRefreshToken;
        return new TokenSet(
            root.GetProperty("access_token").GetString()!,
            refresh,
            DateTimeOffset.UtcNow.AddSeconds(root.GetProperty("expires_in").GetInt32()),
            root.TryGetProperty("scope", out var s) ? s.GetString() ?? "" : "");
    }

    /// <summary>
    /// Attend le callback portant le state attendu. Un callback au state inconnu (onglet d'une tentative
    /// précédente, ou requête forgée) est refusé sans interrompre l'attente.
    /// </summary>
    private static async Task<System.Collections.Specialized.NameValueCollection> WaitForCallbackAsync(TcpListener listener, string expectedState, CancellationToken ct)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(ct);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);

            var requestLine = await reader.ReadLineAsync(ct) ?? "";
            var parts = requestLine.Split(' ');
            var target = parts.Length > 1 ? parts[1] : "";
            var queryIndex = target.IndexOf('?');
            var query = HttpUtility.ParseQueryString(queryIndex >= 0 ? target[(queryIndex + 1)..] : "");

            var isCallback = target.StartsWith("/callback", StringComparison.Ordinal);
            var accepted = isCallback && query["state"] == expectedState;

            var (status, message) = (isCallback, accepted) switch
            {
                (true, true) => ("200 OK", "Autorisation reçue, vous pouvez fermer cet onglet."),
                (true, false) => ("400 Bad Request", "Lien d'autorisation expiré : utilisez le dernier lien affiché dans la console."),
                _ => ("404 Not Found", "Not found"),
            };
            if (isCallback && !accepted)
                Console.WriteLine("Callback ignoré : state inconnu (ancien onglet ?). En attente du bon callback…");

            var payload = Encoding.UTF8.GetBytes($"<html><body style=\"font-family:sans-serif\">{message}</body></html>");
            var header = $"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(header), ct);
            await stream.WriteAsync(payload, ct);

            if (accepted)
                return query;
        }
    }

    /// <summary>Ouvre Google Chrome s'il est installé, sinon le navigateur par défaut.</summary>
    private static void OpenBrowser(string url)
    {
        string[] chromePaths =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe"),
        ];
        var chrome = chromePaths.FirstOrDefault(File.Exists);

        if (chrome is not null)
            Process.Start(new ProcessStartInfo(chrome) { ArgumentList = { url } });
        else
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private static string RandomString(int length)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        return RandomNumberGenerator.GetString(alphabet, length);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

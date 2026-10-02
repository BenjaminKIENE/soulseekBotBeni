using System.Text.Json;
using System.Text.RegularExpressions;
using SpotifySpike;

// Spike phase 1 : OAuth PKCE + lecture de playlists, sortie console.
// Usage : $env:SPOTIFY_CLIENT_ID="..." ; dotnet run --project spikes/SpotifySpike [lien_playlist ...]

Console.OutputEncoding = System.Text.Encoding.UTF8;

var clientId = Environment.GetEnvironmentVariable("SPOTIFY_CLIENT_ID");
if (string.IsNullOrWhiteSpace(clientId))
{
    Console.Error.WriteLine("Variable d'environnement SPOTIFY_CLIENT_ID manquante.");
    return 1;
}
var port = int.TryParse(Environment.GetEnvironmentVariable("SPOTIFY_REDIRECT_PORT"), out var p) ? p : 5543;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
var ct = cts.Token;

using var http = new HttpClient();
var auth = new PkceAuth(http, clientId, port);
Console.WriteLine($"Redirect URI attendue dans le dashboard : {auth.RedirectUri}");

var token = await auth.LoginAsync("playlist-read-private playlist-read-collaborative", ct);
Console.WriteLine($"Connecté. Scopes accordés : {token.Scope}");

var api = new SpotifyApi(http, auth, token);

using (var me = await api.GetAsync("/me", ct))
{
    var root = me.RootElement;
    Console.WriteLine($"Utilisateur : {root.GetProperty("id").GetString()} ({root.GetProperty("display_name").GetString()})");
}

var queue = new Queue<string>(args);
while (true)
{
    string? input;
    if (queue.Count > 0)
    {
        input = queue.Dequeue();
    }
    else
    {
        Console.Write("\nLien ou ID de playlist (vide pour quitter) : ");
        input = Console.ReadLine();
    }
    if (string.IsNullOrWhiteSpace(input))
        break;

    var playlistId = ParsePlaylistId(input.Trim());
    if (playlistId is null)
    {
        Console.WriteLine("Lien non reconnu.");
        continue;
    }

    try
    {
        using (var meta = await api.GetAsync($"/playlists/{playlistId}", ct))
        {
            var root = meta.RootElement;
            var owner = root.GetProperty("owner");
            Console.WriteLine($"\n== {root.GetProperty("name").GetString()} ==");
            Console.WriteLine($"Propriétaire : {owner.GetProperty("id").GetString()} | public : {JsonOrNull(root, "public")} | collaborative : {JsonOrNull(root, "collaborative")}");
            Console.WriteLine($"Champ 'items' présent dans les métadonnées : {root.TryGetProperty("items", out _)}");
        }

        var tracks = await api.GetPlaylistTracksAsync(playlistId, ct);
        Console.WriteLine($"{tracks.Count} titre(s) :");
        foreach (var (t, index) in tracks.Select((t, i) => (t, i + 1)))
            Console.WriteLine($"{index,4}. {string.Join(", ", t.Artists)} — {t.Title} | {t.Album} | {t.Duration:m\\:ss} | ISRC {t.Isrc ?? "?"}");
    }
    catch (SpotifyApiException ex)
    {
        Console.WriteLine($"Erreur API : {ex.Message}");
    }
}

return 0;

static string? ParsePlaylistId(string input)
{
    // https://open.spotify.com/(intl-xx/)playlist/{id}?si=..., spotify:playlist:{id}, ou ID brut.
    var match = Regex.Match(input, @"(?:playlist[/:])([A-Za-z0-9]{22})");
    if (match.Success)
        return match.Groups[1].Value;
    return Regex.IsMatch(input, "^[A-Za-z0-9]{22}$") ? input : null;
}

static string JsonOrNull(JsonElement root, string name) =>
    root.TryGetProperty(name, out var v) ? v.ToString() : "absent";

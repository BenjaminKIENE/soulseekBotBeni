using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Sources;

namespace PlaylistFetcher.Infrastructure.Spotify;

/// <summary>
/// Lecture d'une playlist via l'API Web Spotify (version de février 2026) :
/// métadonnées par GET /playlists/{id}, titres par GET /playlists/{id}/items (champ "item").
/// Seules les playlists de l'utilisateur (ou dont il est collaborateur) exposent leurs titres.
/// </summary>
public sealed class SpotifyPlaylistSource(HttpClient http, SpotifyAuthService auth, ILogger<SpotifyPlaylistSource> logger) : IPlaylistSource
{
    private const string BaseUrl = "https://api.spotify.com/v1";
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(30);

    public bool CanHandle(string link) => SpotifyLink.TryParsePlaylistId(link, out _);

    public async Task<PlaylistSnapshot> GetPlaylistAsync(string link, CancellationToken ct)
    {
        if (!SpotifyLink.TryParsePlaylistId(link, out var playlistId))
            throw new UnsupportedPlaylistLinkException(link);

        string name;
        string? owner;
        using (var meta = await GetAsync($"{BaseUrl}/playlists/{playlistId}", ct))
        {
            if (meta.Status == HttpStatusCode.NotFound)
                throw new PlaylistNotFoundException(
                    "Playlist introuvable. Les playlists générées par Spotify (Daily Mix, « This Is »…) ne sont pas accessibles via l'API.");
            meta.EnsureSuccess();

            var root = meta.Json!.RootElement;
            name = root.GetProperty("name").GetString() ?? "";
            var ownerElement = root.GetProperty("owner");
            owner = ownerElement.TryGetProperty("display_name", out var d) && d.GetString() is { } displayName
                ? displayName
                : ownerElement.GetProperty("id").GetString();
        }

        var tracks = new List<Track>();
        string? next = $"{BaseUrl}/playlists/{playlistId}/items?limit=50&additional_types=track";
        while (next is not null)
        {
            using var page = await GetAsync(next, ct);
            if (page.Status == HttpStatusCode.Forbidden)
                throw new PlaylistAccessDeniedException(
                    $"La playlist « {name} » appartient à {owner} : Spotify ne donne accès qu'au contenu de vos propres playlists. "
                    + "Copiez ses titres dans une de vos playlists, puis importez la copie.");
            page.EnsureSuccess();

            var root = page.Json!.RootElement;
            foreach (var entry in root.GetProperty("items").EnumerateArray())
                if (ParseTrack(entry) is { } track)
                    tracks.Add(track);

            next = root.TryGetProperty("next", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        }

        return new PlaylistSnapshot(playlistId, name, owner, tracks);
    }

    /// <summary>Ignore fichiers locaux, épisodes et titres retirés du catalogue (item null).</summary>
    private static Track? ParseTrack(JsonElement entry)
    {
        if (entry.TryGetProperty("is_local", out var local) && local.ValueKind == JsonValueKind.True)
            return null;
        if (!entry.TryGetProperty("item", out var item) || item.ValueKind != JsonValueKind.Object)
            return null;
        if (item.GetProperty("type").GetString() != "track")
            return null;

        var artists = item.GetProperty("artists").EnumerateArray()
            .Select(a => a.GetProperty("name").GetString() ?? "")
            .Where(a => a.Length > 0)
            .ToList();
        string? isrc = item.TryGetProperty("external_ids", out var ids) && ids.TryGetProperty("isrc", out var i) ? i.GetString() : null;
        var album = item.GetProperty("album");

        return new Track(
            item.GetProperty("name").GetString() ?? "",
            artists,
            album.GetProperty("name").GetString() ?? "",
            TimeSpan.FromMilliseconds(item.GetProperty("duration_ms").GetInt64()),
            isrc,
            item.TryGetProperty("id", out var id) ? id.GetString() : null)
        {
            AlbumArtists = album.TryGetProperty("artists", out var albumArtists)
                ? albumArtists.EnumerateArray().Select(a => a.GetProperty("name").GetString() ?? "").Where(a => a.Length > 0).ToList()
                : [],
            Year = ParseYear(album),
            TrackNumber = OptionalInt(item, "track_number"),
            DiscNumber = OptionalInt(item, "disc_number"),
            CoverUrl = LargestImage(album),
        };
    }

    /// <summary>« release_date » vaut « 1995 », « 1995-06 » ou « 1995-06-12 » selon release_date_precision.</summary>
    private static int? ParseYear(JsonElement album) =>
        album.TryGetProperty("release_date", out var date)
        && date.GetString() is { Length: >= 4 } text
        && int.TryParse(text[..4], out var year)
            ? year
            : null;

    private static int? OptionalInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;

    private static string? LargestImage(JsonElement album) =>
        album.TryGetProperty("images", out var images) && images.ValueKind == JsonValueKind.Array
            ? images.EnumerateArray()
                .OrderByDescending(img => img.TryGetProperty("width", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetInt32() : 0)
                .Select(img => img.GetProperty("url").GetString())
                .FirstOrDefault()
            : null;

    private sealed class ApiResponse(HttpStatusCode status, string url, string body) : IDisposable
    {
        public HttpStatusCode Status { get; } = status;
        public JsonDocument? Json { get; } = status == HttpStatusCode.OK ? JsonDocument.Parse(body) : null;

        public void EnsureSuccess()
        {
            if (Status != HttpStatusCode.OK)
                throw new HttpRequestException($"Spotify a répondu {(int)Status} sur {url} : {body}", null, Status);
        }

        public void Dispose() => Json?.Dispose();
    }

    /// <summary>GET authentifié : un 401 force un refresh puis réessaie ; un 429 attend Retry-After une fois.</summary>
    private async Task<ApiResponse> GetAsync(string url, CancellationToken ct)
    {
        var forceRefresh = false;
        var retriedRateLimit = false;

        while (true)
        {
            var token = await auth.GetAccessTokenAsync(forceRefresh, ct);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.Unauthorized && !forceRefresh)
            {
                forceRefresh = true;
                continue;
            }
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new SourceAuthenticationRequiredException("Spotify refuse l'accès : reconnectez-vous dans les Réglages.");

            if (response.StatusCode == HttpStatusCode.TooManyRequests && !retriedRateLimit)
            {
                var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2);
                if (delay <= MaxRetryAfter)
                {
                    logger.LogInformation("Limite Spotify atteinte, nouvel essai dans {Delay}.", delay);
                    retriedRateLimit = true;
                    await Task.Delay(delay, ct);
                    continue;
                }
            }

            return new ApiResponse(response.StatusCode, url, await response.Content.ReadAsStringAsync(ct));
        }
    }
}

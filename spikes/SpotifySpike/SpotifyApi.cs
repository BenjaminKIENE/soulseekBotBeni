using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace SpotifySpike;

public sealed record SpikeTrack(string Title, IReadOnlyList<string> Artists, string Album, TimeSpan Duration, string? Isrc);

public sealed class SpotifyApiException(HttpStatusCode status, string url, string body)
    : Exception($"{(int)status} {status} sur {url}\n{body}")
{
    public HttpStatusCode Status { get; } = status;
}

public sealed class SpotifyApi(HttpClient http, PkceAuth auth, TokenSet initialToken)
{
    private const string BaseUrl = "https://api.spotify.com/v1";
    private TokenSet _token = initialToken;

    public async Task<JsonDocument> GetAsync(string urlOrPath, CancellationToken ct)
    {
        var url = urlOrPath.StartsWith("https://", StringComparison.Ordinal) ? urlOrPath : BaseUrl + urlOrPath;

        if (_token.ExpiresAt <= DateTimeOffset.UtcNow.AddSeconds(30))
            _token = await auth.RefreshAsync(_token, ct);

        var response = await SendAsync(url, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            _token = await auth.RefreshAsync(_token, ct);
            response = await SendAsync(url, ct);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                throw new SpotifyApiException(response.StatusCode, url, body);
            return JsonDocument.Parse(body);
        }
    }

    private Task<HttpResponseMessage> SendAsync(string url, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token.AccessToken);
        return http.SendAsync(request, ct);
    }

    /// <summary>GET /playlists/{id}/items, paginé par 50 via le lien "next". Ignore épisodes et fichiers locaux.</summary>
    public async Task<List<SpikeTrack>> GetPlaylistTracksAsync(string playlistId, CancellationToken ct)
    {
        var tracks = new List<SpikeTrack>();
        string? next = $"/playlists/{playlistId}/items?limit=50&additional_types=track";

        while (next is not null)
        {
            using var page = await GetAsync(next, ct);
            var root = page.RootElement;

            foreach (var entry in root.GetProperty("items").EnumerateArray())
            {
                if (entry.TryGetProperty("is_local", out var local) && local.GetBoolean())
                    continue;
                if (!entry.TryGetProperty("item", out var track) || track.ValueKind != JsonValueKind.Object)
                    continue;
                if (track.GetProperty("type").GetString() != "track")
                    continue;

                var artists = track.GetProperty("artists").EnumerateArray()
                    .Select(a => a.GetProperty("name").GetString() ?? "")
                    .ToList();
                string? isrc = track.TryGetProperty("external_ids", out var ids) && ids.TryGetProperty("isrc", out var i)
                    ? i.GetString()
                    : null;

                tracks.Add(new SpikeTrack(
                    track.GetProperty("name").GetString() ?? "",
                    artists,
                    track.GetProperty("album").GetProperty("name").GetString() ?? "",
                    TimeSpan.FromMilliseconds(track.GetProperty("duration_ms").GetInt32()),
                    isrc));
            }

            next = root.TryGetProperty("next", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        }

        return tracks;
    }
}

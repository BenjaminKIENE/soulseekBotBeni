namespace PlaylistFetcher.Infrastructure.Spotify;

public sealed class SpotifyOptions
{
    public const string Section = "Spotify";

    /// <summary>Doit correspondre exactement à une redirect URI déclarée dans le dashboard Spotify.</summary>
    public string RedirectUri { get; set; } = "http://127.0.0.1:5543/callback";

    public string Scopes { get; set; } = "playlist-read-private playlist-read-collaborative";
}

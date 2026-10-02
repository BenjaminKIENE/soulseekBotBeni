using System.Text.RegularExpressions;

namespace PlaylistFetcher.Core.Sources;

public static partial class SpotifyLink
{
    /// <summary>
    /// Extrait l'ID d'une playlist depuis https://open.spotify.com/(intl-xx/)playlist/{id}?si=…,
    /// spotify:playlist:{id}, ou un ID brut de 22 caractères.
    /// </summary>
    public static bool TryParsePlaylistId(string? link, out string playlistId)
    {
        playlistId = "";
        if (string.IsNullOrWhiteSpace(link))
            return false;

        var input = link.Trim();
        var match = UrlOrUri().Match(input);
        if (match.Success)
        {
            playlistId = match.Groups["id"].Value;
            return true;
        }

        if (RawId().IsMatch(input))
        {
            playlistId = input;
            return true;
        }

        return false;
    }

    [GeneratedRegex(@"^(?:https?://open\.spotify\.com/(?:intl-[a-z]{2}(?:-[a-z]{2})?/)?playlist/|spotify:playlist:)(?<id>[A-Za-z0-9]{22})(?:[/?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex UrlOrUri();

    [GeneratedRegex("^[A-Za-z0-9]{22}$")]
    private static partial Regex RawId();
}

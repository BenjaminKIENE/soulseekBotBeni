using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core;

public sealed record PlaylistSnapshot(string SourceId, string Name, string? Owner, IReadOnlyList<Track> Tracks);

/// <summary>Source de playlists (Spotify, import texte/CSV…).</summary>
public interface IPlaylistSource
{
    /// <summary>Indique si la source sait traiter ce lien.</summary>
    bool CanHandle(string link);

    Task<PlaylistSnapshot> GetPlaylistAsync(string link, CancellationToken ct);
}

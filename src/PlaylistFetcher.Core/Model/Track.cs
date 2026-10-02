namespace PlaylistFetcher.Core.Model;

/// <summary>Titre normalisé tel que renvoyé par une <c>IPlaylistSource</c>.</summary>
public sealed record Track(
    string Title,
    IReadOnlyList<string> Artists,
    string Album,
    TimeSpan Duration,
    string? Isrc,
    string? SourceId)
{
    public IReadOnlyList<string> AlbumArtists { get; init; } = [];

    /// <summary>Année de sortie de l'album.</summary>
    public int? Year { get; init; }

    public int? TrackNumber { get; init; }
    public int? DiscNumber { get; init; }

    /// <summary>Pochette de l'album (la plus grande disponible).</summary>
    public string? CoverUrl { get; init; }
}

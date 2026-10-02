namespace PlaylistFetcher.Core.Model;

/// <summary>Titre normalisé tel que renvoyé par une <c>IPlaylistSource</c>.</summary>
public sealed record Track(
    string Title,
    IReadOnlyList<string> Artists,
    string Album,
    TimeSpan Duration,
    string? Isrc,
    string? SourceId);

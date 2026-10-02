namespace PlaylistFetcher.Core.Model;

public sealed class Playlist
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string SourceId { get; init; }
    public required string SourceUrl { get; init; }
    public required string Name { get; set; }
    public string? Owner { get; set; }
    public DateTimeOffset ImportedAt { get; init; }

    /// <summary>En pause : la file ne démarre plus de nouveaux titres de cette playlist.</summary>
    public bool IsPaused { get; set; }
    public List<PlaylistTrack> Tracks { get; init; } = [];
}

namespace PlaylistFetcher.Core.Model;

public sealed class Playlist
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string SourceId { get; init; }
    public required string SourceUrl { get; init; }
    public required string Name { get; set; }
    public string? Owner { get; set; }
    public DateTimeOffset ImportedAt { get; init; }
    public List<PlaylistTrack> Tracks { get; init; } = [];
}

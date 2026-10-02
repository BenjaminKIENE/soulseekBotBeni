using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core;

public sealed record PlaylistSummary(
    Guid Id,
    string Name,
    DateTimeOffset ImportedAt,
    int TrackCount,
    IReadOnlyDictionary<TrackState, int> CountsByState);

public interface IPlaylistRepository
{
    Task AddAsync(Playlist playlist, CancellationToken ct);

    /// <summary>Playlists de la plus récente à la plus ancienne, avec le décompte des titres par état.</summary>
    Task<IReadOnlyList<PlaylistSummary>> ListAsync(CancellationToken ct);

    /// <summary>Playlist et ses titres triés par position, ou null.</summary>
    Task<Playlist?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Playlist déjà importée depuis la même source (ID Spotify…), avec ses titres, ou null.</summary>
    Task<Playlist?> FindBySourceIdAsync(string sourceId, CancellationToken ct);

    /// <summary>Persiste les modifications des entités chargées (dont les transitions d'état).</summary>
    Task SaveChangesAsync(CancellationToken ct);
}

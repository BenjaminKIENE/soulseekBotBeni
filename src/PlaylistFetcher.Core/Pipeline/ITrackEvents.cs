using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core.Pipeline;

/// <summary>Diffusion temps réel vers l'interface (implémentée par SignalR dans l'API).</summary>
public interface ITrackEvents
{
    Task TrackChangedAsync(PlaylistTrack track, CancellationToken ct);

    Task ProgressAsync(Guid playlistId, Guid trackId, int? percent, string? status, CancellationToken ct);

    Task PlaylistChangedAsync(Guid playlistId, CancellationToken ct);
}

/// <summary>Pilotage de la file de téléchargement.</summary>
public interface IDownloadQueue
{
    /// <summary>Signale du travail disponible (import, reprise, réglages modifiés).</summary>
    void Wake();
}

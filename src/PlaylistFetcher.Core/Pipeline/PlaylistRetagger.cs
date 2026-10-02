using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Sources;

namespace PlaylistFetcher.Core.Pipeline;

/// <param name="Updated">Titres dont les métadonnées ont été relues sur la source.</param>
/// <param name="Retagged">Fichiers dont les tags ont été réécrits.</param>
/// <param name="Errors">Fichiers en erreur (absent, format illisible…).</param>
public sealed record RetagResult(int Updated, int Retagged, IReadOnlyList<string> Errors);

/// <summary>
/// « Mettre à jour les tags » : relit la playlist sur sa source pour compléter les métadonnées d'album
/// (titres importés avant leur prise en charge), puis réécrit les tags des fichiers déjà téléchargés.
/// </summary>
public sealed class PlaylistRetagger(
    IEnumerable<IPlaylistSource> sources,
    IPlaylistRepository repository,
    ITagWriter tagWriter,
    ILogger<PlaylistRetagger> logger)
{
    public async Task<RetagResult> RetagAsync(Playlist playlist, CancellationToken ct)
    {
        var source = sources.FirstOrDefault(s => s.CanHandle(playlist.SourceUrl))
            ?? throw new UnsupportedPlaylistLinkException(playlist.SourceUrl);
        var snapshot = await source.GetPlaylistAsync(playlist.SourceUrl, ct);

        // Rapprochement par identifiant source, sinon par titre (une même chanson peut figurer deux fois).
        var bySourceId = snapshot.Tracks.Where(t => t.SourceId is not null)
            .GroupBy(t => t.SourceId!)
            .ToDictionary(g => g.Key, g => g.First());
        var updated = 0;
        foreach (var track in playlist.Tracks)
        {
            var fresh = track.SourceId is not null && bySourceId.TryGetValue(track.SourceId, out var byId)
                ? byId
                : snapshot.Tracks.FirstOrDefault(t => t.Title == track.Title && t.Artists.SequenceEqual(track.Artists));
            if (fresh is null)
                continue;
            track.UpdateMetadata(fresh);
            updated++;
        }
        await repository.SaveChangesAsync(ct);

        var retagged = 0;
        var errors = new List<string>();
        foreach (var track in playlist.Tracks.Where(t => t.State == TrackState.Done && t.FilePath is not null))
        {
            if (!File.Exists(track.FilePath))
            {
                errors.Add($"{track.Title} : fichier introuvable");
                continue;
            }
            try
            {
                await tagWriter.WriteAsync(track.FilePath!, track.ToTrack(), ct);
                retagged++;
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Tags non écrits pour « {File} ».", track.FilePath);
                errors.Add($"{track.Title} : modification refusée (protection antivirus du dossier ?)");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Tags non écrits pour « {File} ».", track.FilePath);
                errors.Add($"{track.Title} : {ex.Message}");
            }
        }

        return new RetagResult(updated, retagged, errors);
    }
}

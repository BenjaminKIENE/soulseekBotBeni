using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core.Files;
using PlaylistFetcher.Core.Matching;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Settings;

namespace PlaylistFetcher.Core.Pipeline;

/// <summary>Persiste et diffuse chaque transition d'un titre.</summary>
public interface ITrackSink
{
    Task SaveAsync(PlaylistTrack track, CancellationToken ct);

    /// <summary>Avancement du téléchargement (0-100), non persisté.</summary>
    void ReportProgress(PlaylistTrack track, double percent);
}

/// <summary>Réserve un chemin de destination libre (sans extension) pour un nom de fichier.</summary>
public interface IFileTargets
{
    string Reserve(string directory, string fileStem);

    void Release(string reservedPath);
}

/// <summary>
/// Traite un titre de bout en bout : recherche sur les providers, notation, téléchargement, tags.
/// Chaque transition est persistée via <see cref="ITrackSink"/> avant de passer à l'étape suivante.
/// </summary>
public sealed class TrackPipeline(
    IEnumerable<ISourceProvider> providers,
    IMatcher matcher,
    IFileTargets fileTargets,
    TimeProvider time,
    ILogger<TrackPipeline> logger)
{
    /// <summary>Nombre d'essais de téléchargement d'un même candidat avant échec.</summary>
    public const int DownloadAttempts = 2;

    public async Task RunAsync(PlaylistTrack track, string playlistName, AppSettings settings, string destinationRoot, ITrackSink sink, CancellationToken ct)
    {
        await MoveAsync(track, TrackState.Searching, sink, ct);

        var reference = track.ToTrack();
        var options = settings.ToMatchOptions();
        var results = new List<MatchResult>();
        var searchErrors = new List<string>();

        foreach (var source in providers)
        {
            try
            {
                var candidates = await source.SearchAsync(reference, ct);
                results.AddRange(candidates.Select(c => matcher.Score(reference, c, options)));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Recherche {Provider} échouée pour « {Title} ».", source.Name, track.Title);
                searchErrors.Add(ex.Message);
            }
        }

        var best = results.OrderByDescending(r => r.Score).FirstOrDefault();
        if (best is null)
        {
            await MoveAsync(track, TrackState.Failed, sink, ct, searchErrors.FirstOrDefault() ?? "introuvable");
            return;
        }

        track.SetMatch(best);
        if (best.Score < settings.MatchThreshold)
        {
            await MoveAsync(track, TrackState.NeedsReview, sink, ct, $"score {best.Score:0.00}");
            return;
        }

        await MoveAsync(track, TrackState.Matched, sink, ct);

        var provider = providers.First(p => p.Name == best.Candidate.Source);
        var directory = Path.Combine(destinationRoot, FileNamer.Sanitize(playlistName));
        var stem = FileNamer.Build(settings.NamingPattern, track.Artists, track.Title, track.Album, track.Position);
        var target = fileTargets.Reserve(directory, stem);

        try
        {
            await MoveAsync(track, TrackState.Downloading, sink, ct);
            var progress = new Progress(track, sink);

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    var download = await provider.DownloadAsync(best.Candidate, target, progress, ct);
                    track.SetDownloaded(download.FilePath, download.FormatLabel);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Téléchargement {Attempt}/{Max} échoué pour « {Title} ».", attempt, DownloadAttempts, track.Title);
                    if (attempt >= DownloadAttempts)
                    {
                        await MoveAsync(track, TrackState.Failed, sink, ct, ex.Message);
                        return;
                    }
                }
            }
        }
        finally
        {
            // Réussi : le fichier existe désormais ; échoué : le nom redevient libre.
            fileTargets.Release(target);
        }

        // Tags et pochette : phase 5.
        await MoveAsync(track, TrackState.Tagging, sink, ct);
        await MoveAsync(track, TrackState.Done, sink, ct);
    }

    private async Task MoveAsync(PlaylistTrack track, TrackState state, ITrackSink sink, CancellationToken ct, string? reason = null)
    {
        track.TransitionTo(state, time.GetUtcNow(), reason);
        await sink.SaveAsync(track, ct);
    }

    /// <summary>Relais synchrone (pas de SynchronizationContext) de l'avancement vers le sink.</summary>
    private sealed class Progress(PlaylistTrack track, ITrackSink sink) : IProgress<double>
    {
        public void Report(double value) => sink.ReportProgress(track, value);
    }
}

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

    /// <summary>Avancement du téléchargement, non persisté.</summary>
    void ReportProgress(PlaylistTrack track, DownloadProgress progress);
}

/// <summary>Réserve un chemin de destination libre (sans extension) pour un nom de fichier.</summary>
public interface IFileTargets
{
    string Reserve(string directory, string fileStem);

    void Release(string reservedPath);
}

/// <summary>
/// Traite un titre de bout en bout.
/// Recherche : les sources principales (Soulseek) d'abord, puis les sources de repli (YouTube) si aucun candidat
/// n'atteint le seuil et que le repli est activé. Téléchargement : du meilleur candidat au-dessus du seuil au suivant
/// (au plus <see cref="MaxCandidates"/>) ; si tous échouent, les sources de repli pas encore interrogées le sont.
/// Sous le seuil partout : NeedsReview. Chaque transition est persistée via <see cref="ITrackSink"/>.
/// </summary>
public sealed class TrackPipeline(
    IEnumerable<ISourceProvider> providers,
    IMatcher matcher,
    IFileTargets fileTargets,
    TimeProvider time,
    ILogger<TrackPipeline> logger)
{
    /// <summary>Candidats essayés au plus pour un même titre.</summary>
    public const int MaxCandidates = 4;

    private readonly IReadOnlyList<ISourceProvider> _providers = [.. providers];
    private readonly IMatcher _matcher = matcher;
    private readonly ILogger<TrackPipeline> _logger = logger;

    public async Task RunAsync(PlaylistTrack track, string playlistName, AppSettings settings, string destinationRoot, ITrackSink sink, CancellationToken ct)
    {
        await MoveAsync(track, TrackState.Searching, sink, ct);

        var run = new Run(this, track, settings, ct);
        await run.SearchUntilAcceptableAsync();

        if (run.Results.Count == 0)
        {
            await MoveAsync(track, TrackState.Failed, sink, ct, run.SearchErrors.FirstOrDefault() ?? "introuvable");
            return;
        }

        var directory = Path.Combine(destinationRoot, FileNamer.Sanitize(playlistName));
        var stem = FileNamer.Build(settings.NamingPattern, track.Artists, track.Title, track.Album, track.Position);
        string? lastError = null;

        while (true)
        {
            var next = run.NextAcceptable();
            if (next is null && run.HasUnsearchedProviders)
            {
                // Tous les candidats retenus ont échoué : interroger les sources de repli restantes.
                if (track.State == TrackState.Downloading)
                    await MoveAsync(track, TrackState.Searching, sink, ct, lastError);
                await run.SearchUntilAcceptableAsync();
                next = run.NextAcceptable();
            }

            if (next is null)
            {
                if (run.Tried == 0)
                {
                    var best = run.Best!;
                    track.SetMatch(best);
                    await MoveAsync(track, TrackState.NeedsReview, sink, ct, $"score {best.Score:0.00}");
                }
                else
                {
                    await MoveAsync(track, TrackState.Failed, sink, ct, lastError ?? "téléchargement impossible");
                }
                return;
            }

            track.SetMatch(next);
            if (track.State == TrackState.Searching)
                await MoveAsync(track, TrackState.Matched, sink, ct);
            if (track.State == TrackState.Matched)
                await MoveAsync(track, TrackState.Downloading, sink, ct);
            else
                await sink.SaveAsync(track, ct); // candidat suivant : on reste en Downloading.

            lastError = await TryDownloadAsync(track, next, directory, stem, sink, ct);
            if (lastError is null)
                break;
        }

        // Tags et pochette : phase 5.
        await MoveAsync(track, TrackState.Tagging, sink, ct);
        await MoveAsync(track, TrackState.Done, sink, ct);
    }

    /// <returns>null si le téléchargement a réussi, sinon le dernier message d'erreur.</returns>
    private async Task<string?> TryDownloadAsync(PlaylistTrack track, MatchResult match, string directory, string stem, ITrackSink sink, CancellationToken ct)
    {
        var provider = _providers.First(p => p.Name == match.Candidate.Source);
        var target = fileTargets.Reserve(directory, stem);
        var progress = new Progress(track, sink);
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    var download = await provider.DownloadAsync(match.Candidate, target, progress, ct);
                    track.SetDownloaded(download.FilePath, download.FormatLabel);
                    return null;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Téléchargement {Source} {Attempt}/{Max} échoué pour « {Title} ».",
                        provider.Name, attempt, provider.MaxDownloadAttempts, track.Title);
                    if (attempt >= provider.MaxDownloadAttempts)
                        return ex.Message;
                }
            }
        }
        finally
        {
            // Réussi : le fichier existe désormais ; échoué : le nom redevient libre.
            fileTargets.Release(target);
        }
    }

    private async Task MoveAsync(PlaylistTrack track, TrackState state, ITrackSink sink, CancellationToken ct, string? reason = null)
    {
        track.TransitionTo(state, time.GetUtcNow(), reason);
        await sink.SaveAsync(track, ct);
    }

    /// <summary>État de la recherche d'un titre : sources interrogées, candidats notés, candidats essayés.</summary>
    private sealed class Run(TrackPipeline pipeline, PlaylistTrack track, AppSettings settings, CancellationToken ct)
    {
        private readonly Track _reference = track.ToTrack();
        private readonly MatchOptions _options = settings.ToMatchOptions();
        private readonly HashSet<ISourceProvider> _searched = [];
        private readonly HashSet<Candidate> _tried = [];

        public List<MatchResult> Results { get; } = [];
        public List<string> SearchErrors { get; } = [];
        public int Tried => _tried.Count;
        public MatchResult? Best => Results.MaxBy(r => r.Score);

        private IEnumerable<ISourceProvider> Eligible =>
            pipeline._providers
                .Where(p => !p.IsFallback || settings.YoutubeFallback)
                .OrderBy(p => p.IsFallback);

        public bool HasUnsearchedProviders => _tried.Count < MaxCandidates && Eligible.Any(p => !_searched.Contains(p));

        /// <summary>Interroge les sources restantes, dans l'ordre, jusqu'à obtenir un candidat au-dessus du seuil.</summary>
        public async Task SearchUntilAcceptableAsync()
        {
            foreach (var provider in Eligible.Where(p => !_searched.Contains(p)).ToList())
            {
                _searched.Add(provider);
                try
                {
                    var candidates = await provider.SearchAsync(_reference, ct);
                    Results.AddRange(candidates.Select(c => pipeline._matcher.Score(_reference, c, _options)));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    pipeline._logger.LogWarning(ex, "Recherche {Provider} échouée pour « {Title} ».", provider.Name, track.Title);
                    SearchErrors.Add(ex.Message);
                }

                if (Results.Any(IsUntriedAcceptable))
                    return;
            }
        }

        public MatchResult? NextAcceptable()
        {
            if (_tried.Count >= MaxCandidates)
                return null;
            var next = Results.Where(IsUntriedAcceptable).OrderByDescending(r => r.Score).FirstOrDefault();
            if (next is not null)
                _tried.Add(next.Candidate);
            return next;
        }

        private bool IsUntriedAcceptable(MatchResult r) => r.Score >= settings.MatchThreshold && !_tried.Contains(r.Candidate);
    }

    /// <summary>Relais synchrone (pas de SynchronizationContext) de l'avancement vers le sink.</summary>
    private sealed class Progress(PlaylistTrack track, ITrackSink sink) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => sink.ReportProgress(track, value);
    }
}

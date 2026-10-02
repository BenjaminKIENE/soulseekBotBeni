using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Pipeline;
using PlaylistFetcher.Core.Settings;
using PlaylistFetcher.Infrastructure.Files;

namespace PlaylistFetcher.Infrastructure.Queue;

/// <summary>
/// File de téléchargement : au démarrage, reprend les titres interrompus ; ensuite, lance les titres en attente
/// des playlists non suspendues, dans la limite des téléchargements simultanés des réglages.
/// Chaque titre est traité dans son propre scope (DbContext dédié).
/// </summary>
public sealed class DownloadQueue(
    IServiceScopeFactory scopes,
    ISettingsStore settingsStore,
    ITrackEvents events,
    TimeProvider time,
    ILogger<DownloadQueue> logger) : BackgroundService, IDownloadQueue
{
    /// <summary>Relecture périodique de secours, au cas où un signal serait manqué.</summary>
    private static readonly TimeSpan IdlePoll = TimeSpan.FromSeconds(10);

    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
    });
    private readonly ConcurrentDictionary<Guid, Task> _running = new();

    public void Wake() => _wake.Writer.TryWrite(true);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ResumeInterruptedAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await StartPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Erreur de la file de téléchargement.");
            }

            var signals = _running.Values.Append(_wake.Reader.WaitToReadAsync(stoppingToken).AsTask())
                .Append(Task.Delay(IdlePoll, stoppingToken));
            try
            {
                await Task.WhenAny(signals);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            _wake.Reader.TryRead(out _);
        }

        // Arrêt : on laisse les titres en cours s'interrompre ; ils seront repris au prochain démarrage.
        await Task.WhenAll(_running.Values).ContinueWith(_ => { }, CancellationToken.None);
    }

    private async Task ResumeInterruptedAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPlaylistRepository>();
        var count = await repository.ResetInterruptedAsync(time.GetUtcNow(), ct);
        if (count > 0)
            logger.LogInformation("{Count} titre(s) interrompu(s) remis en attente.", count);

        // Fichiers partiels d'un arrêt brutal : aucun téléchargement n'est encore lancé.
        try
        {
            var deleted = FileTargets.ClearStaging();
            if (deleted > 0)
                logger.LogInformation("{Count} fichier(s) de travail supprimé(s).", deleted);
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Dossier de travail non vidé.");
        }
    }

    private async Task StartPendingAsync(CancellationToken stoppingToken)
    {
        var settings = await settingsStore.GetAsync(stoppingToken);
        var free = settings.MaxConcurrentDownloads - _running.Count;
        if (free <= 0)
            return;

        IReadOnlyList<Guid> next;
        using (var scope = scopes.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IPlaylistRepository>();
            next = await repository.NextPendingTrackIdsAsync(free, _running.Keys.ToList(), stoppingToken);
        }

        foreach (var trackId in next)
        {
            // Enregistré avant démarrage : un titre très rapide ne peut pas se retirer avant d'avoir été ajouté.
            var start = new Task<Task>(async () =>
            {
                try
                {
                    await ProcessAsync(trackId, settings, stoppingToken);
                }
                finally
                {
                    _running.TryRemove(trackId, out _);
                    Wake();
                }
            });
            _running[trackId] = start.Unwrap();
            start.Start(TaskScheduler.Default);
        }
    }

    private async Task ProcessAsync(Guid trackId, AppSettings settings, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPlaylistRepository>();
        var pipeline = scope.ServiceProvider.GetRequiredService<TrackPipeline>();

        var found = await repository.GetTrackAsync(trackId, ct);
        if (found is not { } entry || entry.Track.State != TrackState.Pending)
            return;
        var (track, playlistName) = entry;

        var sink = new Sink(repository, events, logger);
        try
        {
            await pipeline.RunAsync(track, playlistName, settings, DestinationFolder.Resolve(settings), sink, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Arrêt de l'application : reprise au prochain démarrage.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Échec inattendu sur « {Title} ».", track.Title);
            if (TrackStateMachine.CanTransition(track.State, TrackState.Failed))
            {
                track.TransitionTo(TrackState.Failed, time.GetUtcNow(), ex.Message);
                await sink.SaveAsync(track, CancellationToken.None);
            }
        }
    }

    /// <summary>Persiste chaque transition puis la diffuse ; ne diffuse l'avancement que s'il change (pas de 1 %).</summary>
    private sealed class Sink(IPlaylistRepository repository, ITrackEvents events, ILogger logger) : ITrackSink
    {
        private (int? Percent, string? Status) _last = (-1, null);

        public async Task SaveAsync(PlaylistTrack track, CancellationToken ct)
        {
            await repository.SaveChangesAsync(ct);
            _last = (-1, null);
            await events.TrackChangedAsync(track, ct);
        }

        public void ReportProgress(PlaylistTrack track, DownloadProgress progress)
        {
            var current = (progress.Percent is { } p ? (int?)Math.Floor(p) : null, progress.Status);
            if (current == _last)
                return;
            _last = current;
            _ = events.ProgressAsync(track.PlaylistId, track.Id, current.Item1, current.Status, CancellationToken.None)
                .ContinueWith(t => logger.LogDebug(t.Exception, "Diffusion de l'avancement échouée."), TaskContinuationOptions.OnlyOnFaulted);
        }
    }
}

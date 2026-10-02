using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Matching;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Sources;
using PlaylistFetcher.Infrastructure.Youtube;
using Soulseek;
using SoulseekFile = Soulseek.File;

namespace PlaylistFetcher.Infrastructure.Soulseek;

/// <summary>
/// Provider Soulseek (Soulseek.NET 10.0.2) : recherche « artiste titre » normalisée, fichiers audio non verrouillés ;
/// téléchargement dans un fichier temporaire « .part », déplacé une fois complet.
/// Abandon (pour passer au candidat suivant) si le pair ne répond pas, garde trop longtemps en file ou cesse d'envoyer.
/// </summary>
public sealed class SoulseekProvider(SoulseekSession session, ILogger<SoulseekProvider> logger) : ISourceProvider
{
    public const string SourceName = "Soulseek";

    private const int SearchTimeoutMs = 8000;
    private const int MaxFilesConsidered = 400;

    /// <summary>Délai pour que le pair accepte ou mette en file la demande.</summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Attente maximale dans la file d'un pair avant de tenter un autre candidat.</summary>
    private static readonly TimeSpan RemoteQueueTimeout = TimeSpan.FromMinutes(3);

    /// <summary>Transfert sans nouvelle donnée pendant ce délai : considéré bloqué.</summary>
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(60);

    private static readonly HashSet<string> LosslessExtensions = new(StringComparer.OrdinalIgnoreCase) { "flac", "alac", "wav", "aiff", "aif" };

    public string Name => SourceName;

    public bool IsFallback => false;

    /// <summary>Un pair qui échoue est rarement disponible au second essai : on passe au candidat suivant.</summary>
    public int MaxDownloadAttempts => 1;

    public async Task<IReadOnlyList<Candidate>> SearchAsync(Track track, CancellationToken ct)
    {
        var client = await session.GetClientAsync(ct);
        var query = TextNormalizer.Normalize($"{track.Artists.FirstOrDefault()} {track.Title}");

        var (_, responses) = await client.SearchAsync(
            SearchQuery.FromText(query),
            options: new SearchOptions(
                searchTimeout: SearchTimeoutMs,
                responseLimit: 100,
                fileLimit: 5000,
                filterResponses: true,
                fileFilter: f => SoulseekFileName.IsAudio(f.Filename)),
            cancellationToken: ct);

        var candidates = responses
            .SelectMany(r => r.Files.Select(f => ToCandidate(r, f)))
            .Take(MaxFilesConsidered)
            .ToList();
        logger.LogDebug("Soulseek « {Query} » : {Responses} pair(s), {Files} fichier(s).", query, responses.Count, candidates.Count);
        return candidates;
    }

    public async Task<DownloadResult> DownloadAsync(
        Candidate candidate,
        string destinationWithoutExtension,
        IProgress<DownloadProgress> progress,
        CancellationToken ct)
    {
        var peer = candidate.Peer ?? throw new SourceDownloadException("Candidat Soulseek sans pair.");
        var client = await session.GetClientAsync(ct);

        var extension = SoulseekFileName.Parse(candidate.Id).Extension;
        var finalPath = $"{destinationWithoutExtension}.{extension}";
        var partPath = finalPath + ".part";
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);

        using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var phase = "le pair ne répond pas";
        watchdog.CancelAfter(StartTimeout);

        var options = new TransferOptions(
            stateChanged: change =>
            {
                var state = change.Transfer.State;
                if (state.HasFlag(TransferStates.Queued) && state.HasFlag(TransferStates.Remotely))
                {
                    phase = "attente trop longue chez le pair";
                    watchdog.CancelAfter(RemoteQueueTimeout);
                    progress.Report(new DownloadProgress(null, "En file chez le pair"));
                    _ = ReportPlaceInQueueAsync(client, peer.Username, candidate.Id, progress, watchdog.Token);
                }
                else if (state.HasFlag(TransferStates.InProgress))
                {
                    phase = "transfert interrompu";
                    watchdog.CancelAfter(StallTimeout);
                }
            },
            progressUpdated: update =>
            {
                watchdog.CancelAfter(StallTimeout);
                progress.Report(new DownloadProgress(update.Transfer.PercentComplete));
            });

        try
        {
            await client.DownloadAsync(
                peer.Username,
                candidate.Id,
                partPath,
                candidate.Size,
                options: options,
                cancellationToken: watchdog.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            DeleteQuietly(partPath);
            throw new SourceDownloadException($"{peer.Username} : {phase}.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DeleteQuietly(partPath);
            throw new SourceDownloadException($"{peer.Username} : {Describe(ex)}");
        }
        catch
        {
            DeleteQuietly(partPath);
            throw;
        }

        System.IO.File.Move(partPath, finalPath, overwrite: false);
        progress.Report(new DownloadProgress(100));
        return new DownloadResult(finalPath, candidate.QualityLabel);
    }

    private static Candidate ToCandidate(SearchResponse response, SoulseekFile file)
    {
        var (title, folder, extension) = SoulseekFileName.Parse(file.Filename);
        var (quality, label) = Quality(extension, file.BitRate);

        return new Candidate(
            SourceName,
            file.Filename,
            title,
            folder,
            file.Length is { } seconds ? TimeSpan.FromSeconds(seconds) : null,
            quality,
            label,
            new PeerInfo(response.Username, response.HasFreeUploadSlot, response.QueueLength, response.UploadSpeed),
            file.Size);
    }

    private static (AudioQuality Quality, string Label) Quality(string extension, int? bitRate)
    {
        if (LosslessExtensions.Contains(extension))
            return (AudioQuality.Flac, extension.ToUpperInvariant());
        if (extension.Equals("mp3", StringComparison.OrdinalIgnoreCase))
            return bitRate >= 320 ? (AudioQuality.Mp3_320, "MP3 320") : (AudioQuality.Other, bitRate is { } b ? $"MP3 {b}" : "MP3");
        return (AudioQuality.Other, bitRate is { } rate ? $"{extension.ToUpperInvariant()} {rate}" : extension.ToUpperInvariant());
    }

    private async Task ReportPlaceInQueueAsync(ISoulseekClient client, string username, string filename, IProgress<DownloadProgress> progress, CancellationToken ct)
    {
        try
        {
            var place = await client.GetDownloadPlaceInQueueAsync(username, filename, ct);
            progress.Report(new DownloadProgress(null, $"En file chez le pair · {place}"));
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Place en file inconnue chez {Username}.", username);
        }
    }

    private static string Describe(Exception ex) => ex switch
    {
        UserOfflineException => "pair hors ligne",
        TransferRejectedException => $"demande refusée ({ex.Message})",
        TransferSizeMismatchException => "taille de fichier différente de l'annonce",
        _ => ex.Message,
    };

    private static void DeleteQuietly(string path)
    {
        try
        {
            System.IO.File.Delete(path);
        }
        catch (IOException)
        {
        }
    }
}

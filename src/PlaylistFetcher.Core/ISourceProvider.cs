using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core;

/// <param name="FilePath">Chemin final du fichier audio.</param>
/// <param name="FormatLabel">Format réellement obtenu (« AAC 129 », « Opus 160 », « FLAC »…).</param>
public sealed record DownloadResult(string FilePath, string FormatLabel);

/// <summary>Avancement d'un téléchargement : pourcentage, ou statut d'attente (« En file chez le pair · 14 »).</summary>
public sealed record DownloadProgress(double? Percent, string? Status = null);

/// <summary>Source de fichiers audio (Soulseek, YouTube).</summary>
public interface ISourceProvider
{
    string Name { get; }

    /// <summary>Source de repli : interrogée seulement si les autres n'ont rien donné de fiable et si le repli est activé.</summary>
    bool IsFallback { get; }

    /// <summary>Essais de téléchargement d'un même candidat avant de passer au suivant.</summary>
    int MaxDownloadAttempts { get; }

    Task<IReadOnlyList<Candidate>> SearchAsync(Track track, CancellationToken ct);

    /// <param name="destinationWithoutExtension">Chemin cible sans extension ; le provider ajoute celle du format obtenu.</param>
    Task<DownloadResult> DownloadAsync(
        Candidate candidate,
        string destinationWithoutExtension,
        IProgress<DownloadProgress> progress,
        CancellationToken ct);
}

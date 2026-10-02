using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core;

/// <param name="FilePath">Chemin final du fichier audio.</param>
/// <param name="FormatLabel">Format réellement obtenu (« AAC 129 », « Opus 160 », « FLAC »…).</param>
public sealed record DownloadResult(string FilePath, string FormatLabel);

/// <summary>Source de fichiers audio (YouTube, Soulseek).</summary>
public interface ISourceProvider
{
    string Name { get; }

    Task<IReadOnlyList<Candidate>> SearchAsync(Track track, CancellationToken ct);

    /// <param name="destinationWithoutExtension">Chemin cible sans extension ; le provider ajoute celle du format obtenu.</param>
    /// <param name="progress">Avancement de 0 à 100.</param>
    Task<DownloadResult> DownloadAsync(
        Candidate candidate,
        string destinationWithoutExtension,
        IProgress<double> progress,
        CancellationToken ct);
}

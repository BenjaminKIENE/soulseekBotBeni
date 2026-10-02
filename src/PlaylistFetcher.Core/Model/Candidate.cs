namespace PlaylistFetcher.Core.Model;

/// <summary>Catégories de qualité de l'ordre de préférence des réglages (« FLAC », « MP3 320 », « autres »).</summary>
public enum AudioQuality
{
    Flac,
    Mp3_320,
    Other,
}

/// <summary>Résultat de recherche d'un <see cref="ISourceProvider"/>, à noter par le matcher.</summary>
/// <param name="Source">Nom du provider (« YouTube », « Soulseek »).</param>
/// <param name="Id">Identifiant propre à la source (ID vidéo, chemin de fichier chez le pair…).</param>
/// <param name="Title">Titre brut tel que publié (titre de vidéo, nom de fichier).</param>
/// <param name="Uploader">Chaîne ou pair, quand la source en fournit un.</param>
/// <param name="QualityLabel">Libellé affiché (« FLAC », « MP3 320 », « YouTube »…).</param>
public sealed record Candidate(
    string Source,
    string Id,
    string Title,
    string? Uploader,
    TimeSpan? Duration,
    AudioQuality Quality,
    string QualityLabel);

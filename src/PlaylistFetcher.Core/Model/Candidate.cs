namespace PlaylistFetcher.Core.Model;

/// <summary>Catégories de qualité de l'ordre de préférence des réglages (« FLAC », « MP3 320 », « autres »).</summary>
public enum AudioQuality
{
    Flac,
    Mp3_320,
    Other,
}

/// <summary>Disponibilité d'un pair Soulseek au moment de la recherche.</summary>
/// <param name="UploadSpeed">Débit d'envoi annoncé, en octets par seconde.</param>
public sealed record PeerInfo(string Username, bool HasFreeSlot, int QueueLength, int UploadSpeed);

/// <summary>Résultat de recherche d'un <see cref="ISourceProvider"/>, à noter par le matcher.</summary>
/// <param name="Source">Nom du provider (« YouTube », « Soulseek »).</param>
/// <param name="Id">Identifiant propre à la source (ID vidéo, chemin du fichier chez le pair…).</param>
/// <param name="Title">Titre comparé : titre de vidéo, ou nom de fichier sans extension ni numéro de piste.</param>
/// <param name="Context">Texte d'appoint pour la comparaison : chaîne YouTube, dossier parent Soulseek (« Artiste - Album »).</param>
/// <param name="QualityLabel">Libellé affiché (« FLAC », « MP3 320 », « YouTube »…).</param>
/// <param name="Peer">Pair Soulseek ; null pour les autres sources.</param>
/// <param name="Size">Taille du fichier en octets, quand la source la connaît.</param>
public sealed record Candidate(
    string Source,
    string Id,
    string Title,
    string? Context,
    TimeSpan? Duration,
    AudioQuality Quality,
    string QualityLabel,
    PeerInfo? Peer = null,
    long? Size = null);

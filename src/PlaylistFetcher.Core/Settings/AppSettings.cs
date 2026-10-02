namespace PlaylistFetcher.Core.Settings;

/// <summary>Réglages non secrets, saisis une fois dans l'écran Réglages.</summary>
public sealed record AppSettings
{
    public string? SpotifyClientId { get; init; }
    public string? SoulseekUsername { get; init; }
    public string? DestinationFolder { get; init; }
    public string NamingPattern { get; init; } = "{artiste} - {titre}";
    public int MaxConcurrentDownloads { get; init; } = 4;
    public IReadOnlyList<string> QualityOrder { get; init; } = ["FLAC", "MP3 320", "autres"];
    public double MatchThreshold { get; init; } = 0.80;
    public int DurationToleranceSeconds { get; init; } = 3;
    public bool YoutubeFallback { get; init; } = true;

    /// <summary>Messages d'erreur indexés par nom de champ ; vide si les réglages sont valides.</summary>
    public IReadOnlyDictionary<string, string> Validate()
    {
        var errors = new Dictionary<string, string>();

        if (string.IsNullOrWhiteSpace(NamingPattern))
            errors[nameof(NamingPattern)] = "Le modèle de nommage est obligatoire.";
        if (MaxConcurrentDownloads is < 1 or > 16)
            errors[nameof(MaxConcurrentDownloads)] = "Entre 1 et 16 téléchargements simultanés.";
        if (QualityOrder.Count == 0)
            errors[nameof(QualityOrder)] = "L'ordre de qualité ne peut pas être vide.";
        if (double.IsNaN(MatchThreshold) || MatchThreshold is < 0 or > 1)
            errors[nameof(MatchThreshold)] = "Le seuil doit être compris entre 0 et 1.";
        if (DurationToleranceSeconds is < 0 or > 60)
            errors[nameof(DurationToleranceSeconds)] = "La tolérance doit être comprise entre 0 et 60 secondes.";

        return errors;
    }
}

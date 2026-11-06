using PlaylistFetcher.Core.Matching;
using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core.Settings;

/// <summary>Réglages non secrets, saisis une fois dans l'écran Réglages.</summary>
public sealed record AppSettings
{
    /// <summary>Libellés de qualité de l'ordre de préférence, tels qu'affichés.</summary>
    public static readonly IReadOnlyDictionary<string, AudioQuality> QualityLabels = new Dictionary<string, AudioQuality>
    {
        ["FLAC"] = AudioQuality.Flac,
        ["MP3 320"] = AudioQuality.Mp3_320,
        ["autres"] = AudioQuality.Other,
    };

    public string? SpotifyClientId { get; init; }
    public string? SoulseekUsername { get; init; }

    /// <summary>Dossier racine des téléchargements ; vide : dossier Musique de l'utilisateur.</summary>
    public string? DestinationFolder { get; init; }

    public string NamingPattern { get; init; } = "{artiste} - {titre}";
    public int MaxConcurrentDownloads { get; init; } = 4;
    public IReadOnlyList<string> QualityOrder { get; init; } = ["FLAC", "MP3 320", "autres"];
    public double MatchThreshold { get; init; } = 0.80;
    public int DurationToleranceSeconds { get; init; } = 3;
    public bool YoutubeFallback { get; init; } = true;

    public const int DefaultSoulseekListenPort = 50300;

    /// <summary>Port entrant Soulseek ; modifiable dans settings.json, pris en compte au redémarrage.</summary>
    public int SoulseekListenPort { get; init; } = DefaultSoulseekListenPort;

    /// <summary>Poids du matcher ; modifiables dans settings.json, pas exposés dans l'écran Réglages.</summary>
    public MatchWeights MatchWeights { get; init; } = new();

    public MatchOptions ToMatchOptions() => new(
        MatchWeights,
        TimeSpan.FromSeconds(DurationToleranceSeconds),
        QualityOrder.Where(QualityLabels.ContainsKey).Select(l => QualityLabels[l]).ToList());

    /// <summary>Messages d'erreur indexés par nom de champ ; vide si les réglages sont valides.</summary>
    public IReadOnlyDictionary<string, string> Validate()
    {
        var errors = new Dictionary<string, string>();

        if (string.IsNullOrWhiteSpace(NamingPattern))
            errors[nameof(NamingPattern)] = "Le modèle de nommage est obligatoire.";
        else if (!NamingPattern.Contains("{titre}", StringComparison.OrdinalIgnoreCase))
            errors[nameof(NamingPattern)] = "Le modèle de nommage doit contenir {titre}.";
        if (MaxConcurrentDownloads is < 1 or > 16)
            errors[nameof(MaxConcurrentDownloads)] = "Entre 1 et 16 téléchargements simultanés.";
        if (QualityOrder.Count == 0)
            errors[nameof(QualityOrder)] = "L'ordre de qualité ne peut pas être vide.";
        else if (QualityOrder.Any(q => !QualityLabels.ContainsKey(q)) || QualityOrder.Distinct().Count() != QualityOrder.Count)
            errors[nameof(QualityOrder)] = "Ordre de qualité invalide : valeurs attendues FLAC, MP3 320, autres, sans doublon.";
        if (double.IsNaN(MatchThreshold) || MatchThreshold is < 0 or > 1)
            errors[nameof(MatchThreshold)] = "Le seuil doit être compris entre 0 et 1.";
        if (DurationToleranceSeconds is < 0 or > 60)
            errors[nameof(DurationToleranceSeconds)] = "La tolérance doit être comprise entre 0 et 60 secondes.";
        if (SoulseekListenPort is < 1024 or > 65535)
            errors[nameof(SoulseekListenPort)] = "Le port Soulseek doit être compris entre 1024 et 65535.";
        if (MatchWeights.Text < 0 || MatchWeights.Duration < 0 || MatchWeights.Quality < 0
            || MatchWeights.Text + MatchWeights.Duration + MatchWeights.Quality <= 0)
            errors[nameof(MatchWeights)] = "Les poids du matcher doivent être positifs, et non tous nuls.";
        if (DestinationFolder is not null && !Path.IsPathFullyQualified(DestinationFolder))
            errors[nameof(DestinationFolder)] = "Le dossier de destination doit être un chemin complet (ex. D:\\Musique).";

        return errors;
    }
}

using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core.Matching;

/// <summary>Poids relatifs des composantes du score (normalisés à l'usage, leur somme importe peu).</summary>
public sealed record MatchWeights
{
    public double Text { get; init; } = 0.6;
    public double Duration { get; init; } = 0.3;
    public double Quality { get; init; } = 0.1;
}

/// <summary>Paramètres du matcher, issus des réglages.</summary>
public sealed record MatchOptions(
    MatchWeights Weights,
    TimeSpan DurationTolerance,
    IReadOnlyList<AudioQuality> QualityOrder);

/// <param name="Score">Score global de 0 à 1.</param>
/// <param name="Notes">Remarques lisibles expliquant les pénalités (affichées dans l'écran « À vérifier »).</param>
public sealed record MatchResult(Candidate Candidate, double Score, IReadOnlyList<string> Notes);

public interface IMatcher
{
    MatchResult Score(Track reference, Candidate candidate, MatchOptions options);
}

/// <summary>
/// Score pondéré d'un candidat face au titre de référence : ressemblance titre + artiste après normalisation,
/// écart de durée (tolérance puis pénalité linéaire), rang de qualité. Une différence de version
/// (remix, live, extended…) d'un seul côté pénalise fortement le total. Code pur, sans I/O.
/// </summary>
public sealed class Matcher : IMatcher
{
    /// <summary>Au-delà de la tolérance, le score de durée tombe à 0 sur cette plage.</summary>
    private static readonly TimeSpan DurationFalloff = TimeSpan.FromSeconds(30);

    private const double VersionMismatchFactor = 0.7;
    private const double UnknownDurationScore = 0.5;
    private const double MinTokenSimilarity = 0.8;

    public MatchResult Score(Track reference, Candidate candidate, MatchOptions options)
    {
        var notes = new List<string>();

        var text = TextScore(reference, candidate);
        var duration = DurationScore(reference.Duration, candidate.Duration, options.DurationTolerance, notes);
        var quality = QualityScore(candidate.Quality, options.QualityOrder, notes);

        var w = options.Weights;
        var totalWeight = w.Text + w.Duration + w.Quality;
        var score = totalWeight <= 0 ? 0 : (w.Text * text + w.Duration * duration + w.Quality * quality) / totalWeight;

        var referenceTags = TextNormalizer.VersionTags(reference.Title);
        var candidateTags = TextNormalizer.VersionTags(candidate.Title);
        var differing = referenceTags.Except(candidateTags).Concat(candidateTags.Except(referenceTags)).Order().ToList();
        if (differing.Count > 0)
        {
            score *= Math.Pow(VersionMismatchFactor, differing.Count);
            notes.Insert(0, $"Version différente : {string.Join(", ", differing)}");
        }

        return new MatchResult(candidate, Math.Round(Math.Clamp(score, 0, 1), 2), notes);
    }

    private static double TextScore(Track reference, Candidate candidate)
    {
        var candidateTokens = TextNormalizer.Tokens($"{candidate.Title} {TextNormalizer.CleanUploader(candidate.Uploader)}");
        if (candidateTokens.Count == 0)
            return 0;

        var titleTokens = TextNormalizer.Tokens(reference.Title);
        var titleCoverage = Coverage(titleTokens, candidateTokens);

        var artistCoverages = reference.Artists.Select(a => Coverage(TextNormalizer.Tokens(a), candidateTokens)).ToList();
        var artistCoverage = artistCoverages.Count == 0
            ? 1
            : Math.Max(artistCoverages[0], artistCoverages.Skip(1).DefaultIfEmpty(0).Max() * 0.8);

        // Part des mots du candidat expliqués par la référence : pénalise les titres chargés d'autre chose.
        var referenceTokens = titleTokens.Concat(reference.Artists.SelectMany(TextNormalizer.Tokens)).ToList();
        var precision = Coverage(candidateTokens, referenceTokens);

        return 0.55 * titleCoverage + 0.30 * artistCoverage + 0.15 * precision;
    }

    /// <summary>Part des mots de <paramref name="expected"/> retrouvés (à une faute près) dans <paramref name="actual"/>.</summary>
    private static double Coverage(IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        if (expected.Count == 0)
            return 1;
        var found = expected.Count(e => actual.Any(a => TokensMatch(e, a)));
        return (double)found / expected.Count;
    }

    private static bool TokensMatch(string a, string b)
    {
        if (a == b)
            return true;
        if (a.Length < 4 || b.Length < 4)
            return false;
        var distance = Levenshtein(a, b);
        return 1.0 - (double)distance / Math.Max(a.Length, b.Length) >= MinTokenSimilarity;
    }

    private static int Levenshtein(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
            previous[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }

    private static double DurationScore(TimeSpan reference, TimeSpan? candidate, TimeSpan tolerance, List<string> notes)
    {
        if (candidate is null || reference <= TimeSpan.Zero)
        {
            notes.Add("Durée inconnue");
            return UnknownDurationScore;
        }

        var delta = candidate.Value - reference;
        var gap = delta.Duration();
        if (gap <= tolerance)
            return 1;

        var seconds = (int)Math.Round(delta.TotalSeconds);
        notes.Add($"Durée : {(seconds > 0 ? "+" : "")}{seconds} s");
        return Math.Max(0, 1 - (gap - tolerance) / DurationFalloff);
    }

    /// <summary>Premier de l'ordre de préférence : 1 ; dernier : 0,5 ; absent de l'ordre : 0,5.</summary>
    private static double QualityScore(AudioQuality quality, IReadOnlyList<AudioQuality> order, List<string> notes)
    {
        if (quality != AudioQuality.Flac)
            notes.Add("Qualité avec perte");

        var rank = order.ToList().IndexOf(quality);
        if (rank < 0 || order.Count <= 1)
            return rank == 0 ? 1 : 0.5;
        return 1 - 0.5 * rank / (order.Count - 1);
    }
}

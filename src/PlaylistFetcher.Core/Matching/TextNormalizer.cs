using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PlaylistFetcher.Core.Matching;

/// <summary>
/// Normalisation des titres et artistes avant comparaison : casse, accents, mentions « feat. »,
/// habillages de plateforme (« (Official Audio) », « [Clip officiel] »), mentions de remasterisation
/// et d'édition radio. Les marqueurs de version (remix, live, extended…) sont conservés et extraits à part.
/// </summary>
public static partial class TextNormalizer
{
    private static readonly HashSet<string> StopWords = ["the", "a", "an", "and", "et", "le", "la", "les", "l", "de", "des", "du", "x", "vs"];

    /// <summary>Marqueurs de version : leur présence d'un seul côté signale probablement une autre version.</summary>
    private static readonly (string Tag, Regex Pattern)[] VersionMarkers =
    [
        ("remix", new Regex(@"\b(re-?mix|rmx)\b", RegexOptions.Compiled)),
        ("extended", new Regex(@"\bextended\b", RegexOptions.Compiled)),
        ("live", new Regex(@"\blive\b", RegexOptions.Compiled)),
        ("acoustic", new Regex(@"\b(acoustic|acoustique|unplugged)\b", RegexOptions.Compiled)),
        ("instrumental", new Regex(@"\binstrumental\b", RegexOptions.Compiled)),
        ("karaoke", new Regex(@"\bkaraoke\b", RegexOptions.Compiled)),
        ("cover", new Regex(@"\bcover\b", RegexOptions.Compiled)),
        ("sped up", new Regex(@"\b(sped|speed) up\b", RegexOptions.Compiled)),
        ("slowed", new Regex(@"\bslowed\b", RegexOptions.Compiled)),
        ("nightcore", new Regex(@"\bnightcore\b", RegexOptions.Compiled)),
        ("8d", new Regex(@"\b8d\b", RegexOptions.Compiled)),
    ];

    /// <summary>Texte normalisé : minuscules, sans accents, sans habillage, mots séparés par une espace.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        var s = RemoveDiacritics(text).ToLowerInvariant();
        s = s.Replace('’', '\'').Replace('–', '-').Replace('—', '-');
        s = NoiseBrackets().Replace(s, " ");
        s = Featuring().Replace(s, " ");
        s = NoiseSuffix().Replace(s, " ");
        s = Apostrophe().Replace(s, "");
        s = NonAlphanumeric().Replace(s, " ");
        return Spaces().Replace(s, " ").Trim();
    }

    /// <summary>Mots significatifs (mots vides retirés, sauf si le texte n'est fait que de mots vides).</summary>
    public static IReadOnlyList<string> Tokens(string? text)
    {
        var all = Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var significant = all.Where(t => !StopWords.Contains(t)).ToArray();
        return significant.Length > 0 ? significant : all;
    }

    /// <summary>Marqueurs de version présents (« remix », « live »…), sur le texte brut sans accents.</summary>
    public static IReadOnlySet<string> VersionTags(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new HashSet<string>();

        var s = RemoveDiacritics(text).ToLowerInvariant();
        return VersionMarkers.Where(m => m.Pattern.IsMatch(s)).Select(m => m.Tag).ToHashSet();
    }

    /// <summary>Nom de chaîne ou d'artiste sans suffixe de plateforme (« X - Topic », « XVEVO », « X Official »).</summary>
    public static string CleanUploader(string? uploader)
    {
        if (string.IsNullOrWhiteSpace(uploader))
            return "";
        var s = UploaderSuffix().Replace(uploader.Trim(), "");
        return VevoSuffix().Replace(s, "").Trim();
    }

    private static string RemoveDiacritics(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(c);
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    // (Official Audio), [Clip officiel], (Lyrics), (Remastered 2011), (HD), (feat. X)…
    [GeneratedRegex(@"[\(\[][^\)\]]*\b(official|officiel(le)?|audio|video|vid[eé]o|clip|lyrics?|paroles|visuali[sz]er|hd|hq|4k|remaster(ed)?|explicit|feat\.?|ft\.?|featuring|with)\b[^\)\]]*[\)\]]")]
    private static partial Regex NoiseBrackets();

    // feat. X / ft. X / featuring X jusqu'à la prochaine parenthèse, crochet ou tiret.
    [GeneratedRegex(@"\b(feat\.?|ft\.?|featuring)\s+[^\(\)\[\]\-]*")]
    private static partial Regex Featuring();

    // « - Radio Edit », « - Remastered 2011 », « - 2011 Remaster », « - Original Mix », « - Single Version »…
    [GeneratedRegex(@"\s-\s*(radio edit|(\d{4}\s+)?remaster(ed)?(\s+\d{4})?(\s+version)?|original mix|single version|album version|mono|stereo)\b.*$")]
    private static partial Regex NoiseSuffix();

    [GeneratedRegex(@"'")]
    private static partial Regex Apostrophe();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NonAlphanumeric();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\s*-\s*topic$|\s+official$", RegexOptions.IgnoreCase)]
    private static partial Regex UploaderSuffix();

    [GeneratedRegex(@"vevo$", RegexOptions.IgnoreCase)]
    private static partial Regex VevoSuffix();
}

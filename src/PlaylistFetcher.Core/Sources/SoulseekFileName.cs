using System.Text.RegularExpressions;

namespace PlaylistFetcher.Core.Sources;

/// <summary>
/// Découpe un chemin de fichier partagé sur Soulseek (« @@share\Musique\Artiste - Album\01 - Titre.flac »)
/// en titre comparable (nom sans extension ni numéro de piste) et contexte (dossier parent).
/// </summary>
public static partial class SoulseekFileName
{
    public static readonly IReadOnlySet<string> AudioExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "flac", "mp3", "m4a", "aac", "ogg", "opus", "wav", "aiff", "aif", "alac", "wma" };

    public static (string Title, string? Folder, string Extension) Parse(string path)
    {
        var segments = path.Split('\\', '/').Where(s => s.Length > 0).ToArray();
        var fileName = segments.Length > 0 ? segments[^1] : path;
        var folder = segments.Length > 1 ? segments[^2] : null;

        var dot = fileName.LastIndexOf('.');
        var extension = dot > 0 ? fileName[(dot + 1)..].ToLowerInvariant() : "";
        var stem = dot > 0 ? fileName[..dot] : fileName;

        var title = TrackNumber().Replace(stem, "").Trim();
        // Dossiers « CD1 », « Disc 2 » : le contexte utile est un niveau au-dessus.
        if (folder is not null && DiscFolder().IsMatch(folder) && segments.Length > 2)
            folder = segments[^3];

        return (title.Length > 0 ? title : stem, folder, extension);
    }

    public static bool IsAudio(string path) => AudioExtensions.Contains(Parse(path).Extension);

    // « 01 - », « 01. », « 07_ », « A2 - », « 1-03 », « 01 Titre » en début de nom ;
    // un nombre sans zéro initial ni séparateur (« 99 Luftballons ») fait partie du titre.
    [GeneratedRegex(@"^\s*(?:\d{1,2}[-.])?(?:[a-d]?\d{1,3}\s*[-._)]\s*|0\d\s+)", RegexOptions.IgnoreCase)]
    private static partial Regex TrackNumber();

    [GeneratedRegex(@"^(cd|dis[ck])\s*\d+$", RegexOptions.IgnoreCase)]
    private static partial Regex DiscFolder();
}

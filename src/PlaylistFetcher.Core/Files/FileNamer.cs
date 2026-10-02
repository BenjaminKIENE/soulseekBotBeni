using System.Text;
using System.Text.RegularExpressions;

namespace PlaylistFetcher.Core.Files;

/// <summary>
/// Construit un nom de fichier valide sous Windows à partir du modèle de nommage des réglages.
/// Champs : {artiste}, {titre}, {album}, {numero}.
/// </summary>
public static partial class FileNamer
{
    private const int MaxLength = 150;
    private const string Fallback = "Sans titre";

    private static readonly HashSet<string> ReservedNames =
    [
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    ];

    public static string Build(string pattern, IReadOnlyList<string> artists, string title, string album, int position)
    {
        var name = Placeholder().Replace(pattern, m => m.Groups["field"].Value.ToLowerInvariant() switch
        {
            "artiste" => string.Join(", ", artists),
            "titre" => title,
            "album" => album,
            "numero" => position.ToString("00"),
            _ => m.Value,
        });
        return Sanitize(name);
    }

    /// <summary>Rend un segment de chemin (nom de fichier ou de dossier) valide sous Windows.</summary>
    public static string Sanitize(string name)
    {
        var builder = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            builder.Append(c switch
            {
                '/' or '\\' or '|' => '-',
                ':' => '-',
                '"' => '\'',
                '<' or '>' or '?' or '*' => '_',
                _ when char.IsControl(c) => ' ',
                _ => c,
            });
        }

        var result = Spaces().Replace(builder.ToString(), " ").Trim().TrimEnd('.', ' ');
        if (result.Length > MaxLength)
            result = result[..MaxLength].TrimEnd('.', ' ');
        if (result.Length == 0)
            return Fallback;

        var stem = result.Split('.')[0];
        return ReservedNames.Contains(stem.ToUpperInvariant()) ? "_" + result : result;
    }

    [GeneratedRegex(@"\{(?<field>[a-zA-Z]+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}

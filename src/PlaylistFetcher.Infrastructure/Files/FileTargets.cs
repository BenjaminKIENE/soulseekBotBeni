using System.Collections.Concurrent;
using PlaylistFetcher.Core.Pipeline;
using PlaylistFetcher.Core.Settings;

namespace PlaylistFetcher.Infrastructure.Files;

/// <summary>
/// Choisit un chemin libre : « nom », sinon « nom (2) », « nom (3) »… Un nom est considéré pris s'il existe
/// un fichier de même nom (toute extension) ou s'il a déjà été réservé par un téléchargement en cours.
/// </summary>
public sealed class FileTargets : IFileTargets
{
    private readonly ConcurrentDictionary<string, byte> _reserved = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();

    public string Reserve(string directory, string fileStem)
    {
        lock (_lock)
        {
            for (var n = 1; ; n++)
            {
                var stem = n == 1 ? fileStem : $"{fileStem} ({n})";
                var candidate = Path.Combine(directory, stem);
                var taken = _reserved.ContainsKey(candidate)
                    || (Directory.Exists(directory) && Directory.EnumerateFiles(directory, EscapeWildcards(stem) + ".*").Any());
                if (!taken)
                {
                    _reserved[candidate] = 0;
                    return candidate;
                }
            }
        }
    }

    public void Release(string reservedPath) => _reserved.TryRemove(reservedPath, out _);

    // « [ » n'est pas un joker sous Windows, mais « * » et « ? » le sont ; FileNamer les a déjà remplacés.
    private static string EscapeWildcards(string stem) => stem.Replace("*", "_").Replace("?", "_");
}

/// <summary>Dossier racine des téléchargements : réglage, sinon « Musique\PlaylistFetcher ».</summary>
public static class DestinationFolder
{
    public static string Resolve(AppSettings settings) =>
        settings.DestinationFolder
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "PlaylistFetcher");
}

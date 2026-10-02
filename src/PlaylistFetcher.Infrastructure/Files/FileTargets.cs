using PlaylistFetcher.Core.Pipeline;
using PlaylistFetcher.Core.Settings;

namespace PlaylistFetcher.Infrastructure.Files;

/// <summary>
/// Dossier de travail : %LOCALAPPDATA%\PlaylistFetcher\staging (hors des dossiers protégés par l'antivirus).
/// Rangement : « nom », sinon « nom (2) », « nom (3) »… ; un nom est pris si un fichier de même nom existe,
/// quelle que soit son extension.
/// </summary>
public sealed class FileTargets : IFileTargets
{
    private readonly Lock _lock = new();

    public string StagingPath(Guid trackId)
    {
        Directory.CreateDirectory(AppPaths.StagingDirectory);
        var stem = Path.Combine(AppPaths.StagingDirectory, trackId.ToString("N"));
        // Restes d'un essai précédent du même titre.
        foreach (var leftover in Directory.EnumerateFiles(AppPaths.StagingDirectory, Path.GetFileName(stem) + ".*"))
            File.Delete(leftover);
        return stem;
    }

    public string Place(string stagedFile, string directory, string fileStem)
    {
        var extension = Path.GetExtension(stagedFile);
        lock (_lock)
        {
            Directory.CreateDirectory(directory);
            for (var n = 1; ; n++)
            {
                var stem = n == 1 ? fileStem : $"{fileStem} ({n})";
                if (Directory.EnumerateFiles(directory, stem + ".*").Any())
                    continue;

                var destination = Path.Combine(directory, stem + extension);
                File.Move(stagedFile, destination);
                return destination;
            }
        }
    }

    /// <summary>Vide le dossier de travail (au démarrage : aucun téléchargement n'est en cours).</summary>
    public static int ClearStaging()
    {
        if (!Directory.Exists(AppPaths.StagingDirectory))
            return 0;
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(AppPaths.StagingDirectory))
        {
            File.Delete(file);
            count++;
        }
        return count;
    }
}

/// <summary>Dossier racine des téléchargements : réglage, sinon « Musique\PlaylistFetcher ».</summary>
public static class DestinationFolder
{
    public static string Resolve(AppSettings settings) =>
        settings.DestinationFolder
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "PlaylistFetcher");
}

namespace PlaylistFetcher.Infrastructure;

/// <summary>Dossier de données utilisateur de l'application (hors dépôt).</summary>
public static class AppPaths
{
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PlaylistFetcher");

    public static string Database => Path.Combine(DataDirectory, "playlistfetcher.db");

    public static string Settings => Path.Combine(DataDirectory, "settings.json");

    /// <summary>Téléchargements en cours, tagués ici avant d'être rangés dans la bibliothèque.</summary>
    public static string StagingDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlaylistFetcher", "staging");
}

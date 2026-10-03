using System.Diagnostics;

namespace PlaylistFetcher.Api.Endpoints;

public sealed record OpenUrlRequest(string Url);

/// <summary>
/// Ouvre un lien dans Google Chrome (navigateur par défaut à défaut). Nécessaire dans la fenêtre Tauri,
/// où un lien « nouvel onglet » ne fait rien. Limité aux liens d'écoute YouTube : l'API ne lance pas d'URL arbitraire.
/// </summary>
public static class BrowserEndpoints
{
    private static readonly string[] AllowedHosts = ["www.youtube.com", "youtube.com", "music.youtube.com", "youtu.be"];

    public static void MapBrowserEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/open-url", (OpenUrlRequest request) =>
        {
            if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri)
                || uri.Scheme != Uri.UriSchemeHttps
                || !AllowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
                return Results.BadRequest(new { title = "Lien non autorisé." });

            OpenInBrowser(uri.AbsoluteUri);
            return Results.NoContent();
        });
    }

    private static void OpenInBrowser(string url)
    {
        string[] chromePaths =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe"),
        ];

        if (chromePaths.FirstOrDefault(File.Exists) is { } chrome)
            Process.Start(new ProcessStartInfo(chrome) { ArgumentList = { url }, UseShellExecute = false });
        else
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}

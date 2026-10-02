using PlaylistFetcher.Core.Settings;
using PlaylistFetcher.Core.Sources;
using PlaylistFetcher.Infrastructure.Spotify;

namespace PlaylistFetcher.Api.Endpoints;

public sealed record SpotifyStatusResponse(bool ClientIdConfigured, bool Connected, string? DisplayName, string RedirectUri);

public static class SpotifyEndpoints
{
    public static void MapSpotifyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/spotify");

        group.MapGet("/status", async (SpotifyAuthService auth, ISettingsStore store, CancellationToken ct) =>
        {
            var settings = await store.GetAsync(ct);
            var account = await auth.GetAccountAsync(ct);
            return Results.Ok(new SpotifyStatusResponse(
                settings.SpotifyClientId is not null,
                account is not null,
                account?.DisplayName ?? account?.UserId,
                auth.RedirectUri));
        });

        // Le front navigue vers cette URL ; elle redirige vers la page d'autorisation Spotify.
        group.MapGet("/login", async (SpotifyAuthService auth, IConfiguration config, CancellationToken ct) =>
        {
            try
            {
                return Results.Redirect(await auth.BuildAuthorizeUrlAsync(ct));
            }
            catch (SourceAuthenticationRequiredException ex)
            {
                return Results.Redirect(SettingsPageUrl(config, "error", ex.Message));
            }
        });

        group.MapPost("/logout", async (SpotifyAuthService auth, CancellationToken ct) =>
        {
            await auth.LogoutAsync(ct);
            return Results.NoContent();
        });

        // Redirect URI déclarée dans le dashboard Spotify : http://127.0.0.1:5543/callback
        app.MapGet("/callback", async (string? code, string? state, string? error,
            SpotifyAuthService auth, IConfiguration config, ILogger<SpotifyAuthService> logger, CancellationToken ct) =>
        {
            try
            {
                await auth.CompleteLoginAsync(code, state, error, ct);
                return Results.Redirect(SettingsPageUrl(config, "connected", null));
            }
            catch (Exception ex) when (ex is SourceAuthenticationRequiredException or HttpRequestException)
            {
                logger.LogWarning(ex, "Échec de la connexion Spotify.");
                return Results.Redirect(SettingsPageUrl(config, "error", ex.Message));
            }
        });
    }

    /// <summary>Retour vers l'écran Réglages du front (servi par l'API, ou par ng serve en développement).</summary>
    private static string SettingsPageUrl(IConfiguration config, string status, string? message)
    {
        var baseUrl = (config["Frontend:BaseUrl"] ?? "").TrimEnd('/');
        var url = $"{baseUrl}/settings?spotify={status}";
        return message is null ? url : $"{url}&message={Uri.EscapeDataString(message)}";
    }
}

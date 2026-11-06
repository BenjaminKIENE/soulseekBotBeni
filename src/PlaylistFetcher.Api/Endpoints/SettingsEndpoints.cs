using PlaylistFetcher.Core.Pipeline;
using PlaylistFetcher.Core.Settings;
using PlaylistFetcher.Infrastructure.Files;
using PlaylistFetcher.Infrastructure.Soulseek;

namespace PlaylistFetcher.Api.Endpoints;

/// <summary>Réglages vus par le front : les secrets ne sont jamais renvoyés, seulement leur présence.</summary>
public sealed record SettingsResponse(AppSettings Settings, bool HasSoulseekPassword, bool SpotifyConnected, string DefaultDestinationFolder);

/// <param name="SoulseekPassword"><c>null</c> : inchangé ; chaîne vide : supprimé ; sinon : remplacé.</param>
public sealed record SettingsUpdateRequest(AppSettings Settings, string? SoulseekPassword);

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/settings");

        group.MapGet("/", async (ISettingsStore store, CancellationToken ct) =>
            Results.Ok(await BuildResponseAsync(store, ct)));

        group.MapPut("/", async (SettingsUpdateRequest request, ISettingsStore store, IDownloadQueue queue,
            SoulseekSession soulseek, CancellationToken ct) =>
        {
            var previous = await store.GetAsync(ct);
            // Réglages éditables seulement dans settings.json : le front ne les envoie pas, on les conserve.
            var settings = Normalize(request.Settings) with
            {
                SoulseekListenPort = previous.SoulseekListenPort,
                MatchWeights = previous.MatchWeights,
            };
            var errors = settings.Validate();
            if (errors.Count > 0)
                return Results.ValidationProblem(errors.ToDictionary(e => e.Key, e => new[] { e.Value }));

            var previousUsername = previous.SoulseekUsername;
            await store.SaveAsync(settings, ct);

            if (request.SoulseekPassword is not null)
                await store.SetSecretAsync(
                    SecretNames.SoulseekPassword,
                    request.SoulseekPassword.Length == 0 ? null : request.SoulseekPassword,
                    ct);

            if (request.SoulseekPassword is not null || previousUsername != settings.SoulseekUsername)
                soulseek.RequestReconnect();
            // Le nombre de téléchargements simultanés a pu augmenter.
            queue.Wake();

            return Results.Ok(await BuildResponseAsync(store, ct));
        });
    }

    private static async Task<SettingsResponse> BuildResponseAsync(ISettingsStore store, CancellationToken ct) => new(
        await store.GetAsync(ct),
        await store.HasSecretAsync(SecretNames.SoulseekPassword, ct),
        await store.HasSecretAsync(SecretNames.SpotifyTokens, ct),
        DestinationFolder.Resolve(new AppSettings()));

    private static AppSettings Normalize(AppSettings s) => s with
    {
        SpotifyClientId = NullIfBlank(s.SpotifyClientId),
        SoulseekUsername = NullIfBlank(s.SoulseekUsername),
        DestinationFolder = NullIfBlank(s.DestinationFolder),
        NamingPattern = s.NamingPattern.Trim(),
    };

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

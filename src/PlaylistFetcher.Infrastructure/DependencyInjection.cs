using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Settings;
using PlaylistFetcher.Infrastructure.Persistence;
using PlaylistFetcher.Infrastructure.Processes;
using PlaylistFetcher.Infrastructure.Settings;
using PlaylistFetcher.Infrastructure.Spotify;

namespace PlaylistFetcher.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Les secrets sont chiffrés avec DPAPI : Windows requis.");

        Directory.CreateDirectory(AppPaths.DataDirectory);

        services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={AppPaths.Database}"));
        services.AddScoped<IPlaylistRepository, PlaylistRepository>();

        services.AddSingleton<ISecretProtector, DpapiSecretProtector>();
        services.AddSingleton<ISettingsStore>(sp => new JsonSettingsStore(
            AppPaths.Settings,
            sp.GetRequiredService<ISecretProtector>(),
            sp.GetRequiredService<ILogger<JsonSettingsStore>>()));

        services.AddSingleton(TimeProvider.System);
        services.AddOptions<SpotifyOptions>().BindConfiguration(SpotifyOptions.Section);
        services.AddHttpClient(SpotifyAuthService.HttpClientName);
        services.AddSingleton<SpotifyAuthService>();
        services.AddHttpClient<IPlaylistSource, SpotifyPlaylistSource>();

        services.AddSingleton<ProcessRunner>();
        services.AddSingleton<ToolsStatus>();

        return services;
    }

    /// <summary>Crée ou met à jour la base au démarrage.</summary>
    public static void MigrateDatabase(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
    }
}

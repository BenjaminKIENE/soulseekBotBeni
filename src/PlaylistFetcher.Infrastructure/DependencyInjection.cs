using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PlaylistFetcher.Core;
using PlaylistFetcher.Infrastructure.Persistence;

namespace PlaylistFetcher.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        Directory.CreateDirectory(AppPaths.DataDirectory);

        services.AddDbContext<AppDbContext>(o => o.UseSqlite($"Data Source={AppPaths.Database}"));
        services.AddScoped<IPlaylistRepository, PlaylistRepository>();
        return services;
    }

    /// <summary>Crée ou met à jour la base au démarrage.</summary>
    public static void MigrateDatabase(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
    }
}

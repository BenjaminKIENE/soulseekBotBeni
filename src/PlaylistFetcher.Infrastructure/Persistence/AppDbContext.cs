using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Playlist> Playlists => Set<Playlist>();
    public DbSet<PlaylistTrack> Tracks => Set<PlaylistTrack>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // SQLite ne sait ni trier ni comparer des DateTimeOffset stockés en texte.
        builder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Playlist>(e =>
        {
            e.HasKey(p => p.Id);
            e.HasIndex(p => p.ImportedAt);
            e.HasIndex(p => p.SourceId).IsUnique();
            e.HasMany(p => p.Tracks).WithOne().HasForeignKey(t => t.PlaylistId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<PlaylistTrack>(e =>
        {
            e.HasKey(t => t.Id);
            e.HasIndex(t => new { t.PlaylistId, t.Position });
            e.HasIndex(t => t.State);
            e.Property(t => t.State).HasConversion<string>();
        });
    }
}

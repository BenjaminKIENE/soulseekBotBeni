using Microsoft.EntityFrameworkCore;
using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Infrastructure.Persistence;

public sealed class PlaylistRepository(AppDbContext db) : IPlaylistRepository
{
    public async Task AddAsync(Playlist playlist, CancellationToken ct)
    {
        db.Playlists.Add(playlist);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PlaylistSummary>> ListAsync(CancellationToken ct)
    {
        var playlists = await db.Playlists.AsNoTracking()
            .OrderByDescending(p => p.ImportedAt)
            .Select(p => new { p.Id, p.Name, p.ImportedAt })
            .ToListAsync(ct);

        var counts = await db.Tracks.AsNoTracking()
            .GroupBy(t => new { t.PlaylistId, t.State })
            .Select(g => new { g.Key.PlaylistId, g.Key.State, Count = g.Count() })
            .ToListAsync(ct);

        return playlists.Select(p =>
        {
            var byState = counts.Where(c => c.PlaylistId == p.Id).ToDictionary(c => c.State, c => c.Count);
            return new PlaylistSummary(p.Id, p.Name, p.ImportedAt, byState.Values.Sum(), byState);
        }).ToList();
    }

    public Task<Playlist?> GetAsync(Guid id, CancellationToken ct) =>
        db.Playlists
            .Include(p => p.Tracks.OrderBy(t => t.Position))
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Playlist?> FindBySourceIdAsync(string sourceId, CancellationToken ct) =>
        db.Playlists
            .Include(p => p.Tracks.OrderBy(t => t.Position))
            .FirstOrDefaultAsync(p => p.SourceId == sourceId, ct);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

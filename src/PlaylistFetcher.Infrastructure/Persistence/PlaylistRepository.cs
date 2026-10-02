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

    private static readonly TrackState[] InterruptedStates =
        [TrackState.Searching, TrackState.Matched, TrackState.Downloading, TrackState.Tagging];

    public async Task<int> ResetInterruptedAsync(DateTimeOffset now, CancellationToken ct)
    {
        var interrupted = await db.Tracks.Where(t => InterruptedStates.Contains(t.State)).ToListAsync(ct);
        foreach (var track in interrupted)
            track.TransitionTo(TrackState.Pending, now, "repris après un arrêt");
        await db.SaveChangesAsync(ct);
        return interrupted.Count;
    }

    public async Task<IReadOnlyList<Guid>> NextPendingTrackIdsAsync(int count, IReadOnlyCollection<Guid> exclude, CancellationToken ct) =>
        await (
            from t in db.Tracks.AsNoTracking()
            join p in db.Playlists on t.PlaylistId equals p.Id
            where t.State == TrackState.Pending && !p.IsPaused && !exclude.Contains(t.Id)
            orderby p.ImportedAt, t.Position
            select t.Id)
        .Take(count)
        .ToListAsync(ct);

    public async Task<(PlaylistTrack Track, string PlaylistName)?> GetTrackAsync(Guid trackId, CancellationToken ct)
    {
        var track = await db.Tracks.FirstOrDefaultAsync(t => t.Id == trackId, ct);
        if (track is null)
            return null;
        var name = await db.Playlists.Where(p => p.Id == track.PlaylistId).Select(p => p.Name).FirstAsync(ct);
        return (track, name);
    }

    public async Task<IReadOnlyList<(PlaylistTrack Track, string PlaylistName)>> ListNeedingReviewAsync(CancellationToken ct)
    {
        var rows = await (
            from t in db.Tracks
            join p in db.Playlists on t.PlaylistId equals p.Id
            where t.State == TrackState.NeedsReview
            orderby p.ImportedAt, t.Position
            select new { Track = t, p.Name })
            .ToListAsync(ct);
        return rows.Select(r => (r.Track, r.Name)).ToList();
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

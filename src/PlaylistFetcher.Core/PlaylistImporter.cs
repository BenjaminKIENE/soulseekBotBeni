using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Sources;

namespace PlaylistFetcher.Core;

public sealed record ImportResult(Playlist Playlist, bool AlreadyImported);

/// <summary>Importe une playlist depuis la première source capable de traiter le lien ; tous les titres partent en Pending.</summary>
public sealed class PlaylistImporter(IEnumerable<IPlaylistSource> sources, IPlaylistRepository repository, TimeProvider time)
{
    public async Task<ImportResult> ImportAsync(string link, CancellationToken ct)
    {
        var source = sources.FirstOrDefault(s => s.CanHandle(link))
            ?? throw new UnsupportedPlaylistLinkException(link);

        var snapshot = await source.GetPlaylistAsync(link, ct);

        if (await repository.FindBySourceIdAsync(snapshot.SourceId, ct) is { } existing)
            return new ImportResult(existing, AlreadyImported: true);

        var now = time.GetUtcNow();
        var playlist = new Playlist
        {
            SourceId = snapshot.SourceId,
            SourceUrl = link.Trim(),
            Name = snapshot.Name,
            Owner = snapshot.Owner,
            ImportedAt = now,
        };
        playlist.Tracks.AddRange(snapshot.Tracks.Select((t, i) => PlaylistTrack.FromTrack(t, playlist.Id, i + 1, now)));

        await repository.AddAsync(playlist, ct);
        return new ImportResult(playlist, AlreadyImported: false);
    }
}

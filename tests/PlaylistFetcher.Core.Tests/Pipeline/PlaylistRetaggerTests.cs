using Microsoft.Extensions.Logging.Abstractions;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Pipeline;

namespace PlaylistFetcher.Core.Tests.Pipeline;

public sealed class PlaylistRetaggerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("pf-retag-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Track Fresh(string title, string id, int year) =>
        new(title, ["Artiste"], "Album", TimeSpan.FromMinutes(3), $"ISRC{id}", id)
        { Year = year, TrackNumber = 1, CoverUrl = $"https://img/{id}" };

    private PlaylistTrack Done(string title, string id, bool withFile)
    {
        var track = PlaylistTrack.FromTrack(new Track(title, ["Artiste"], "Album", TimeSpan.FromMinutes(3), null, id), Guid.Empty, 1, DateTimeOffset.UnixEpoch);
        var path = Path.Combine(_dir, title + ".m4a");
        if (withFile)
            File.WriteAllText(path, "audio");
        foreach (var state in new[] { TrackState.Searching, TrackState.Matched, TrackState.Downloading })
            track.TransitionTo(state, DateTimeOffset.UnixEpoch);
        track.SetDownloaded(path, "AAC 130");
        track.TransitionTo(TrackState.Tagging, DateTimeOffset.UnixEpoch);
        track.TransitionTo(TrackState.Done, DateTimeOffset.UnixEpoch);
        return track;
    }

    [Fact]
    public async Task Refreshes_metadata_and_retags_existing_files()
    {
        var playlist = new Playlist { SourceId = "p", SourceUrl = "https://example/p", Name = "P" };
        playlist.Tracks.Add(Done("Torture", "t1", withFile: true));
        playlist.Tracks.Add(Done("Explosive", "t2", withFile: false));
        var pending = PlaylistTrack.FromTrack(new Track("Pending", ["Artiste"], "Album", TimeSpan.FromMinutes(3), null, "t3"), Guid.Empty, 3, DateTimeOffset.UnixEpoch);
        playlist.Tracks.Add(pending);

        var source = new FakeSource([Fresh("Torture", "t1", 1984), Fresh("Explosive", "t2", 2023), Fresh("Pending", "t3", 2001)]);
        var tags = new RecordingTagWriter();
        var retagger = new PlaylistRetagger([source], new NoopRepository(), tags, NullLogger<PlaylistRetagger>.Instance);

        var result = await retagger.RetagAsync(playlist, CancellationToken.None);

        Assert.Equal(3, result.Updated);
        Assert.Equal(1, result.Retagged);
        Assert.Equal(["Explosive : fichier introuvable"], result.Errors);
        Assert.Equal(2001, pending.Year);
        var (_, metadata) = Assert.Single(tags.Written);
        Assert.Equal(1984, metadata.Year);
        Assert.Equal("ISRCt1", metadata.Isrc);
        Assert.Equal("https://img/t1", metadata.CoverUrl);
    }

    private sealed class FakeSource(IReadOnlyList<Track> tracks) : IPlaylistSource
    {
        public bool CanHandle(string link) => true;

        public Task<PlaylistSnapshot> GetPlaylistAsync(string link, CancellationToken ct) =>
            Task.FromResult(new PlaylistSnapshot("p", "P", null, tracks));
    }

    private sealed class RecordingTagWriter : ITagWriter
    {
        public List<(string Path, Track Metadata)> Written { get; } = [];

        public Task WriteAsync(string filePath, Track metadata, CancellationToken ct)
        {
            Written.Add((filePath, metadata));
            return Task.CompletedTask;
        }
    }

    private sealed class NoopRepository : IPlaylistRepository
    {
        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
        public Task AddAsync(Playlist playlist, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlaylistSummary>> ListAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<Playlist?> GetAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<Playlist?> FindBySourceIdAsync(string sourceId, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> ResetInterruptedAsync(DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> NextPendingTrackIdsAsync(int count, IReadOnlyCollection<Guid> exclude, CancellationToken ct) => throw new NotSupportedException();
        public Task<(PlaylistTrack Track, string PlaylistName)?> GetTrackAsync(Guid trackId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<(PlaylistTrack Track, string PlaylistName)>> ListNeedingReviewAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}

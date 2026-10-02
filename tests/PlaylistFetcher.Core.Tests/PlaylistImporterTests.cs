using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Sources;

namespace PlaylistFetcher.Core.Tests;

public class PlaylistImporterTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-10-02T12:00:00Z");

    [Fact]
    public async Task Imports_all_tracks_in_order_as_Pending()
    {
        var repository = new InMemoryRepository();
        var importer = NewImporter(repository, new FakeSource("pl1", "Warm-up samedi", "Marée basse", "Nightbus to Perrache"));

        var result = await importer.ImportAsync(" https://example/pl1 ", CancellationToken.None);

        Assert.False(result.AlreadyImported);
        Assert.Equal("https://example/pl1", result.Playlist.SourceUrl);
        Assert.Equal(Now, result.Playlist.ImportedAt);
        Assert.Equal(["Marée basse", "Nightbus to Perrache"], result.Playlist.Tracks.Select(t => t.Title));
        Assert.Equal([1, 2], result.Playlist.Tracks.Select(t => t.Position));
        Assert.All(result.Playlist.Tracks, t =>
        {
            Assert.Equal(TrackState.Pending, t.State);
            Assert.Equal(result.Playlist.Id, t.PlaylistId);
        });
        Assert.Single(repository.Playlists);
    }

    [Fact]
    public async Task Returns_existing_playlist_when_already_imported()
    {
        var repository = new InMemoryRepository();
        var importer = NewImporter(repository, new FakeSource("pl1", "Warm-up samedi", "Marée basse"));
        var first = await importer.ImportAsync("https://example/pl1", CancellationToken.None);

        var second = await importer.ImportAsync("https://example/pl1?si=other", CancellationToken.None);

        Assert.True(second.AlreadyImported);
        Assert.Equal(first.Playlist.Id, second.Playlist.Id);
        Assert.Single(repository.Playlists);
    }

    [Fact]
    public async Task Unsupported_link_throws()
    {
        var importer = NewImporter(new InMemoryRepository(), new FakeSource("pl1", "x") { Handles = false });

        await Assert.ThrowsAsync<UnsupportedPlaylistLinkException>(() => importer.ImportAsync("n'importe quoi", CancellationToken.None));
    }

    private static PlaylistImporter NewImporter(InMemoryRepository repository, params IPlaylistSource[] sources) =>
        new(sources, repository, new FixedTime(Now));

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeSource(string id, string name, params string[] titles) : IPlaylistSource
    {
        public bool Handles { get; init; } = true;

        public bool CanHandle(string link) => Handles;

        public Task<PlaylistSnapshot> GetPlaylistAsync(string link, CancellationToken ct) =>
            Task.FromResult(new PlaylistSnapshot(id, name, "owner",
                titles.Select(t => new Track(t, ["Artiste"], "Album", TimeSpan.FromMinutes(3), null, null)).ToList()));
    }

    private sealed class InMemoryRepository : IPlaylistRepository
    {
        public List<Playlist> Playlists { get; } = [];

        public Task AddAsync(Playlist playlist, CancellationToken ct)
        {
            Playlists.Add(playlist);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<PlaylistSummary>> ListAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<Playlist?> GetAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(Playlists.FirstOrDefault(p => p.Id == id));

        public Task<Playlist?> FindBySourceIdAsync(string sourceId, CancellationToken ct) =>
            Task.FromResult(Playlists.FirstOrDefault(p => p.SourceId == sourceId));

        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;

        public Task<int> ResetInterruptedAsync(DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> NextPendingTrackIdsAsync(int count, IReadOnlyCollection<Guid> exclude, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<(PlaylistTrack Track, string PlaylistName)?> GetTrackAsync(Guid trackId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<(PlaylistTrack Track, string PlaylistName)>> ListNeedingReviewAsync(CancellationToken ct) =>
            throw new NotSupportedException();
    }
}

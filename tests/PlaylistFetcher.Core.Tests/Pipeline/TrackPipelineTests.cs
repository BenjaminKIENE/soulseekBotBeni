using Microsoft.Extensions.Logging.Abstractions;
using PlaylistFetcher.Core.Matching;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Pipeline;
using PlaylistFetcher.Core.Settings;

namespace PlaylistFetcher.Core.Tests.Pipeline;

public class TrackPipelineTests
{
    private static readonly AppSettings Settings = new();
    private const string Root = @"D:\Musique";

    private static PlaylistTrack NewTrack() => PlaylistTrack.FromTrack(
        new Track("Rainbow in the Sky", ["Paul Elstak"], "May the Forze", TimeSpan.FromSeconds(207), null, null),
        Guid.NewGuid(), 25, DateTimeOffset.UnixEpoch);

    private static readonly PeerInfo FastPeer = new("peer", true, 0, 2_000_000);

    private static Candidate Slsk(string id, string title = "Rainbow in the Sky") =>
        new("Soulseek", id, title, "Paul Elstak - May the Forze", TimeSpan.FromSeconds(207), AudioQuality.Flac, "FLAC", FastPeer, 30_000_000);

    private static Candidate Yt(string id, string title = "Rainbow in the Sky") =>
        new("YouTube", id, title, "Paul Elstak - Topic", TimeSpan.FromSeconds(208), AudioQuality.Other, "YouTube");

    private static Candidate Unrelated(string source) =>
        new(source, "x", "Crazy Frog - Axel F", "Crazy Frog", TimeSpan.FromSeconds(207), AudioQuality.Other, "YouTube");

    private static TrackPipeline NewPipeline(FakeTargets? targets = null, params FakeProvider[] providers) =>
        new(providers, new Matcher(), targets ?? new FakeTargets(), TimeProvider.System, NullLogger<TrackPipeline>.Instance);

    private static Task Run(TrackPipeline pipeline, PlaylistTrack track, RecordingSink? sink = null, AppSettings? settings = null) =>
        pipeline.RunAsync(track, "P", settings ?? Settings, Root, sink ?? new RecordingSink(), CancellationToken.None);

    [Fact]
    public async Task Nominal_path_persists_every_state_and_reaches_Done()
    {
        var soulseek = FakeProvider.Primary("Soulseek", [Slsk("a")]);
        var sink = new RecordingSink();
        var track = NewTrack();

        await NewPipeline(null, soulseek).RunAsync(track, "Warm-up: samedi", Settings, Root, sink, CancellationToken.None);

        Assert.Equal(
            [TrackState.Searching, TrackState.Matched, TrackState.Downloading, TrackState.Tagging, TrackState.Done],
            sink.SavedStates);
        Assert.Equal("Soulseek", track.MatchSource);
        Assert.Equal("FLAC", track.MatchQuality);
        Assert.Equal(@"D:\Musique\Warm-up- samedi\Paul Elstak - Rainbow in the Sky.flac", track.FilePath);
        Assert.Equal([50.0, 100.0], sink.Progress.Select(p => p.Percent!.Value));
    }

    [Fact]
    public async Task Youtube_is_not_searched_when_soulseek_has_an_acceptable_candidate()
    {
        var soulseek = FakeProvider.Primary("Soulseek", [Slsk("a")]);
        var youtube = FakeProvider.Fallback("YouTube", [Yt("v")]);

        await Run(NewPipeline(null, soulseek, youtube), NewTrack());

        Assert.Equal(0, youtube.Searches);
    }

    [Fact]
    public async Task Falls_back_to_youtube_when_soulseek_is_below_threshold()
    {
        var soulseek = FakeProvider.Primary("Soulseek", [Unrelated("Soulseek")]);
        var youtube = FakeProvider.Fallback("YouTube", [Yt("v")]);
        var track = NewTrack();

        await Run(NewPipeline(null, soulseek, youtube), track);

        Assert.Equal(TrackState.Done, track.State);
        Assert.Equal("YouTube", track.MatchSource);
    }

    [Fact]
    public async Task Fallback_disabled_sends_to_review_without_searching_youtube()
    {
        var soulseek = FakeProvider.Primary("Soulseek", [Unrelated("Soulseek")]);
        var youtube = FakeProvider.Fallback("YouTube", [Yt("v")]);
        var track = NewTrack();

        await Run(NewPipeline(null, soulseek, youtube), track, settings: Settings with { YoutubeFallback = false });

        Assert.Equal(TrackState.NeedsReview, track.State);
        Assert.Equal(0, youtube.Searches);
    }

    [Fact]
    public async Task Soulseek_error_falls_back_to_youtube()
    {
        var soulseek = FakeProvider.Primary("Soulseek", []) with { SearchError = "Soulseek n'est pas connecté." };
        var youtube = FakeProvider.Fallback("YouTube", [Yt("v")]);
        var track = NewTrack();

        await Run(NewPipeline(null, soulseek, youtube), track);

        Assert.Equal("YouTube", track.MatchSource);
        Assert.Equal(TrackState.Done, track.State);
    }

    [Fact]
    public async Task Failed_peer_moves_on_to_the_next_soulseek_candidate()
    {
        var soulseek = FakeProvider.Primary("Soulseek", [Slsk("first"), Slsk("second")]) with { FailingIds = new HashSet<string> { "first" } };
        var sink = new RecordingSink();
        var track = NewTrack();

        await Run(NewPipeline(null, soulseek), track, sink);

        Assert.Equal(TrackState.Done, track.State);
        Assert.Equal(["first", "second"], soulseek.DownloadedIds);
        Assert.Equal("second", track.MatchId);
        Assert.DoesNotContain(TrackState.Searching, sink.SavedStates.Skip(1));
    }

    [Fact]
    public async Task All_soulseek_candidates_failing_triggers_a_youtube_search()
    {
        var soulseek = FakeProvider.Primary("Soulseek", [Slsk("first")]) with { FailingIds = new HashSet<string> { "first" } };
        var youtube = FakeProvider.Fallback("YouTube", [Yt("v")]);
        var sink = new RecordingSink();
        var track = NewTrack();

        await Run(NewPipeline(null, soulseek, youtube), track, sink);

        Assert.Equal(TrackState.Done, track.State);
        Assert.Equal("YouTube", track.MatchSource);
        Assert.Equal(
            [TrackState.Searching, TrackState.Matched, TrackState.Downloading,
             TrackState.Searching, TrackState.Matched, TrackState.Downloading, TrackState.Tagging, TrackState.Done],
            sink.SavedStates);
    }

    [Fact]
    public async Task Everything_failing_ends_in_Failed_with_the_last_error()
    {
        var soulseek = FakeProvider.Primary("Soulseek", [Slsk("first")]) with { FailingIds = new HashSet<string> { "first" } };
        var youtube = FakeProvider.Fallback("YouTube", [Yt("v")]) with { FailingIds = new HashSet<string> { "v" } };
        var track = NewTrack();

        await Run(NewPipeline(null, soulseek, youtube), track);

        Assert.Equal(TrackState.Failed, track.State);
        Assert.Equal("v injoignable", track.StateReason);
        Assert.Equal(2, youtube.DownloadedIds.Count); // MaxDownloadAttempts de YouTube
    }

    [Fact]
    public async Task At_most_MaxCandidates_are_tried()
    {
        var candidates = Enumerable.Range(1, 6).Select(i => Slsk($"c{i}")).ToList();
        var soulseek = FakeProvider.Primary("Soulseek", candidates) with { FailingIds = candidates.Select(c => c.Id).ToHashSet() };
        var track = NewTrack();

        await Run(NewPipeline(null, soulseek), track);

        Assert.Equal(TrackState.Failed, track.State);
        Assert.Equal(TrackPipeline.MaxCandidates, soulseek.DownloadedIds.Count);
    }

    [Fact]
    public async Task Best_below_threshold_everywhere_goes_to_review_without_download()
    {
        var soulseek = FakeProvider.Primary("Soulseek", [Unrelated("Soulseek")]);
        var youtube = FakeProvider.Fallback("YouTube", [Unrelated("YouTube")]);
        var sink = new RecordingSink();
        var track = NewTrack();

        await Run(NewPipeline(null, soulseek, youtube), track, sink);

        Assert.Equal([TrackState.Searching, TrackState.NeedsReview], sink.SavedStates);
        Assert.StartsWith("score 0", track.StateReason);
        Assert.Empty(soulseek.DownloadedIds);
        Assert.Empty(youtube.DownloadedIds);
    }

    [Fact]
    public async Task No_candidate_anywhere_fails_as_not_found()
    {
        var track = NewTrack();

        await Run(NewPipeline(null, FakeProvider.Primary("Soulseek", []), FakeProvider.Fallback("YouTube", [])), track);

        Assert.Equal(TrackState.Failed, track.State);
        Assert.Equal("introuvable", track.StateReason);
    }

    [Fact]
    public async Task Search_errors_everywhere_fail_with_the_first_message()
    {
        var track = NewTrack();
        var soulseek = FakeProvider.Primary("Soulseek", []) with { SearchError = "Soulseek n'est pas connecté." };
        var youtube = FakeProvider.Fallback("YouTube", []) with { SearchError = "yt-dlp introuvable" };

        await Run(NewPipeline(null, soulseek, youtube), track);

        Assert.Equal(TrackState.Failed, track.State);
        Assert.Equal("Soulseek n'est pas connecté.", track.StateReason);
    }

    [Fact]
    public async Task Youtube_download_is_retried_before_giving_up_on_the_candidate()
    {
        var youtube = FakeProvider.Fallback("YouTube", [Yt("v")]) with { FailuresBeforeSuccess = 1 };
        var track = NewTrack();

        await Run(NewPipeline(null, youtube), track);

        Assert.Equal(TrackState.Done, track.State);
        Assert.Equal(["v", "v"], youtube.DownloadedIds);
    }

    [Fact]
    public async Task Host_cancellation_propagates_and_leaves_the_track_in_progress()
    {
        using var cts = new CancellationTokenSource();
        var soulseek = FakeProvider.Primary("Soulseek", [Slsk("a")]) with { OnDownload = cts.Cancel };
        var track = NewTrack();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            NewPipeline(null, soulseek).RunAsync(track, "P", Settings, Root, new RecordingSink(), cts.Token));

        Assert.Equal(TrackState.Downloading, track.State);
    }

    [Fact]
    public async Task Naming_pattern_and_reserved_target_are_used_and_released()
    {
        var targets = new FakeTargets { Suffix = " (2)" };
        var track = NewTrack();

        await Run(NewPipeline(targets, FakeProvider.Primary("Soulseek", [Slsk("a")])), track, settings: Settings with { NamingPattern = "{numero} - {titre}" });

        Assert.Equal(@"D:\Musique\P\25 - Rainbow in the Sky (2).flac", track.FilePath);
        Assert.Equal([@"D:\Musique\P\25 - Rainbow in the Sky (2)"], targets.Released);
    }

    private sealed class RecordingSink : ITrackSink
    {
        public List<TrackState> SavedStates { get; } = [];
        public List<DownloadProgress> Progress { get; } = [];

        public Task SaveAsync(PlaylistTrack track, CancellationToken ct)
        {
            if (SavedStates.Count == 0 || SavedStates[^1] != track.State)
                SavedStates.Add(track.State);
            return Task.CompletedTask;
        }

        public void ReportProgress(PlaylistTrack track, DownloadProgress progress) => Progress.Add(progress);
    }

    private sealed class FakeTargets : IFileTargets
    {
        public string Suffix { get; init; } = "";
        public List<string> Released { get; } = [];

        public string Reserve(string directory, string fileStem) => Path.Combine(directory, fileStem + Suffix);

        public void Release(string reservedPath) => Released.Add(reservedPath);
    }

    private sealed record FakeProvider(string Name, bool IsFallback, int MaxDownloadAttempts, IReadOnlyList<Candidate> Results) : ISourceProvider
    {
        public static FakeProvider Primary(string name, IReadOnlyList<Candidate> results) => new(name, false, 1, results);
        public static FakeProvider Fallback(string name, IReadOnlyList<Candidate> results) => new(name, true, 2, results);

        public string? SearchError { get; init; }
        public ISet<string> FailingIds { get; init; } = new HashSet<string>();
        public int FailuresBeforeSuccess { get; init; }
        public Action? OnDownload { get; init; }

        public int Searches { get; private set; }
        public List<string> DownloadedIds { get; } = [];

        public Task<IReadOnlyList<Candidate>> SearchAsync(Track track, CancellationToken ct)
        {
            Searches++;
            return SearchError is null ? Task.FromResult(Results) : throw new InvalidOperationException(SearchError);
        }

        public Task<DownloadResult> DownloadAsync(Candidate candidate, string destinationWithoutExtension, IProgress<DownloadProgress> progress, CancellationToken ct)
        {
            DownloadedIds.Add(candidate.Id);
            OnDownload?.Invoke();
            ct.ThrowIfCancellationRequested();
            if (FailingIds.Contains(candidate.Id) || DownloadedIds.Count <= FailuresBeforeSuccess)
                throw new IOException($"{candidate.Id} injoignable");

            progress.Report(new DownloadProgress(50));
            progress.Report(new DownloadProgress(100));
            var extension = candidate.Quality == AudioQuality.Flac ? ".flac" : ".m4a";
            return Task.FromResult(new DownloadResult(destinationWithoutExtension + extension, candidate.QualityLabel));
        }
    }
}

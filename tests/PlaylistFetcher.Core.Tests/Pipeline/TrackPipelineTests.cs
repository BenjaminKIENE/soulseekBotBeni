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

    private static Candidate Good => new("Fake", "good", "Rainbow in the Sky", "Paul Elstak - Topic", TimeSpan.FromSeconds(208), AudioQuality.Other, "YouTube");
    private static Candidate Poor => new("Fake", "poor", "Crazy Frog - Axel F", "Crazy Frog", TimeSpan.FromSeconds(207), AudioQuality.Other, "YouTube");

    private static TrackPipeline NewPipeline(FakeProvider provider, FakeTargets? targets = null) =>
        new([provider], new Matcher(), targets ?? new FakeTargets(), TimeProvider.System, NullLogger<TrackPipeline>.Instance);

    [Fact]
    public async Task Nominal_path_persists_every_state_and_reaches_Done()
    {
        var provider = new FakeProvider([Good]);
        var sink = new RecordingSink();
        var track = NewTrack();

        await NewPipeline(provider).RunAsync(track, "Warm-up: samedi", Settings, Root, sink, CancellationToken.None);

        Assert.Equal(
            [TrackState.Searching, TrackState.Matched, TrackState.Downloading, TrackState.Tagging, TrackState.Done],
            sink.SavedStates);
        Assert.Equal("Fake", track.MatchSource);
        Assert.Equal("AAC 129", track.MatchQuality);
        Assert.Equal(@"D:\Musique\Warm-up- samedi\Paul Elstak - Rainbow in the Sky.m4a", track.FilePath);
        Assert.Equal([50.0, 100.0], sink.Progress);
    }

    [Fact]
    public async Task Best_score_below_threshold_goes_to_review_without_download()
    {
        var provider = new FakeProvider([Poor]);
        var sink = new RecordingSink();
        var track = NewTrack();

        await NewPipeline(provider).RunAsync(track, "P", Settings, Root, sink, CancellationToken.None);

        Assert.Equal([TrackState.Searching, TrackState.NeedsReview], sink.SavedStates);
        Assert.StartsWith("score 0", track.StateReason);
        Assert.Equal("poor", track.MatchId);
        Assert.Equal(0, provider.Downloads);
    }

    [Fact]
    public async Task No_candidate_fails_as_not_found()
    {
        var sink = new RecordingSink();
        var track = NewTrack();

        await NewPipeline(new FakeProvider([])).RunAsync(track, "P", Settings, Root, sink, CancellationToken.None);

        Assert.Equal(TrackState.Failed, track.State);
        Assert.Equal("introuvable", track.StateReason);
    }

    [Fact]
    public async Task Search_error_fails_with_its_message()
    {
        var sink = new RecordingSink();
        var track = NewTrack();

        await NewPipeline(new FakeProvider([]) { SearchError = "yt-dlp introuvable" }).RunAsync(track, "P", Settings, Root, sink, CancellationToken.None);

        Assert.Equal(TrackState.Failed, track.State);
        Assert.Equal("yt-dlp introuvable", track.StateReason);
    }

    [Fact]
    public async Task Download_is_retried_once_then_succeeds()
    {
        var provider = new FakeProvider([Good]) { FailuresBeforeSuccess = 1 };
        var track = NewTrack();

        await NewPipeline(provider).RunAsync(track, "P", Settings, Root, new RecordingSink(), CancellationToken.None);

        Assert.Equal(TrackState.Done, track.State);
        Assert.Equal(2, provider.Downloads);
    }

    [Fact]
    public async Task Download_fails_after_the_allowed_attempts()
    {
        var provider = new FakeProvider([Good]) { FailuresBeforeSuccess = 5 };
        var track = NewTrack();

        await NewPipeline(provider).RunAsync(track, "P", Settings, Root, new RecordingSink(), CancellationToken.None);

        Assert.Equal(TrackState.Failed, track.State);
        Assert.Equal("réseau coupé", track.StateReason);
        Assert.Equal(TrackPipeline.DownloadAttempts, provider.Downloads);
    }

    [Fact]
    public async Task Reserved_target_is_released_after_failure()
    {
        var targets = new FakeTargets();
        var provider = new FakeProvider([Good]) { FailuresBeforeSuccess = 5 };

        await NewPipeline(provider, targets).RunAsync(NewTrack(), "P", Settings, Root, new RecordingSink(), CancellationToken.None);

        Assert.Equal([@"D:\Musique\P\Paul Elstak - Rainbow in the Sky"], targets.Released);
    }

    [Fact]
    public async Task Cancellation_propagates_and_leaves_the_track_in_progress()
    {
        var provider = new FakeProvider([Good]) { CancelOnDownload = true };
        var track = NewTrack();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            NewPipeline(provider).RunAsync(track, "P", Settings, Root, new RecordingSink(), CancellationToken.None));

        Assert.Equal(TrackState.Downloading, track.State);
    }

    [Fact]
    public async Task Naming_pattern_and_reserved_target_are_used()
    {
        var targets = new FakeTargets { Suffix = " (2)" };
        var track = NewTrack();
        var settings = Settings with { NamingPattern = "{numero} - {titre}" };

        await NewPipeline(new FakeProvider([Good]), targets).RunAsync(track, "P", settings, Root, new RecordingSink(), CancellationToken.None);

        Assert.Equal(@"D:\Musique\P\25 - Rainbow in the Sky (2).m4a", track.FilePath);
    }

    private sealed class RecordingSink : ITrackSink
    {
        public List<TrackState> SavedStates { get; } = [];
        public List<double> Progress { get; } = [];

        public Task SaveAsync(PlaylistTrack track, CancellationToken ct)
        {
            SavedStates.Add(track.State);
            return Task.CompletedTask;
        }

        public void ReportProgress(PlaylistTrack track, double percent) => Progress.Add(percent);
    }

    private sealed class FakeTargets : IFileTargets
    {
        public string Suffix { get; init; } = "";

        public List<string> Released { get; } = [];

        public string Reserve(string directory, string fileStem) => Path.Combine(directory, fileStem + Suffix);

        public void Release(string reservedPath) => Released.Add(reservedPath);
    }

    private sealed class FakeProvider(IReadOnlyList<Candidate> results) : ISourceProvider
    {
        public string? SearchError { get; init; }
        public int FailuresBeforeSuccess { get; init; }
        public bool CancelOnDownload { get; init; }
        public int Downloads { get; private set; }

        public string Name => "Fake";

        public Task<IReadOnlyList<Candidate>> SearchAsync(Track track, CancellationToken ct) =>
            SearchError is null ? Task.FromResult(results) : throw new InvalidOperationException(SearchError);

        public Task<DownloadResult> DownloadAsync(Candidate candidate, string destinationWithoutExtension, IProgress<double> progress, CancellationToken ct)
        {
            Downloads++;
            if (CancelOnDownload)
                throw new OperationCanceledException();
            if (Downloads <= FailuresBeforeSuccess)
                throw new IOException("réseau coupé");

            progress.Report(50);
            progress.Report(100);
            return Task.FromResult(new DownloadResult(destinationWithoutExtension + ".m4a", "AAC 129"));
        }
    }
}

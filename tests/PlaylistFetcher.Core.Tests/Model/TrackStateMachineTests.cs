using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core.Tests.Model;

public class TrackStateMachineTests
{
    private static readonly HashSet<(TrackState, TrackState)> Expected =
    [
        (TrackState.Pending, TrackState.Searching),
        (TrackState.Searching, TrackState.Matched),
        (TrackState.Searching, TrackState.NeedsReview),
        (TrackState.Searching, TrackState.Failed),
        (TrackState.Searching, TrackState.Pending),
        (TrackState.Matched, TrackState.Downloading),
        (TrackState.Matched, TrackState.Pending),
        (TrackState.Downloading, TrackState.Tagging),
        (TrackState.Downloading, TrackState.Searching),
        (TrackState.Downloading, TrackState.Failed),
        (TrackState.Downloading, TrackState.Pending),
        (TrackState.Downloading, TrackState.NeedsReview),
        (TrackState.Tagging, TrackState.Done),
        (TrackState.Tagging, TrackState.Failed),
        (TrackState.Tagging, TrackState.Pending),
        (TrackState.Failed, TrackState.Pending),
        (TrackState.NeedsReview, TrackState.Matched),
        (TrackState.NeedsReview, TrackState.Searching),
        (TrackState.NeedsReview, TrackState.Failed),
        (TrackState.NeedsReview, TrackState.Pending),
    ];

    public static TheoryData<TrackState, TrackState> AllPairs()
    {
        var data = new TheoryData<TrackState, TrackState>();
        foreach (var from in Enum.GetValues<TrackState>())
            foreach (var to in Enum.GetValues<TrackState>())
                data.Add(from, to);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    public void CanTransition_matches_the_specified_table(TrackState from, TrackState to)
    {
        Assert.Equal(Expected.Contains((from, to)), TrackStateMachine.CanTransition(from, to));
    }

    [Fact]
    public void Done_is_terminal()
    {
        Assert.Empty(TrackStateMachine.NextStates(TrackState.Done));
    }

    [Fact]
    public void Nominal_path_reaches_Done()
    {
        var track = NewTrack();
        var now = DateTimeOffset.Parse("2026-10-02T12:00:00Z");

        foreach (var state in new[] { TrackState.Searching, TrackState.Matched, TrackState.Downloading, TrackState.Tagging, TrackState.Done })
        {
            now = now.AddSeconds(1);
            track.TransitionTo(state, now);
        }

        Assert.Equal(TrackState.Done, track.State);
        Assert.Equal(now, track.StateChangedAt);
    }

    [Fact]
    public void Forbidden_transition_throws_and_keeps_state()
    {
        var track = NewTrack();

        var ex = Assert.Throws<InvalidTrackTransitionException>(() => track.TransitionTo(TrackState.Done, DateTimeOffset.UtcNow));

        Assert.Equal(TrackState.Pending, ex.From);
        Assert.Equal(TrackState.Done, ex.To);
        Assert.Equal(TrackState.Pending, track.State);
    }

    [Fact]
    public void Transition_records_reason_and_clears_it_on_next_transition()
    {
        var track = NewTrack();
        track.TransitionTo(TrackState.Searching, DateTimeOffset.UtcNow);
        track.TransitionTo(TrackState.Failed, DateTimeOffset.UtcNow, "introuvable");
        Assert.Equal("introuvable", track.StateReason);

        track.TransitionTo(TrackState.Pending, DateTimeOffset.UtcNow);
        Assert.Null(track.StateReason);
    }

    [Fact]
    public void FromTrack_starts_in_Pending()
    {
        var track = NewTrack();

        Assert.Equal(TrackState.Pending, track.State);
        Assert.Equal(["Lune Verte"], track.Artists);
    }

    private static PlaylistTrack NewTrack() => PlaylistTrack.FromTrack(
        new Track("Marée basse", ["Lune Verte"], "Album", TimeSpan.FromSeconds(222), "FR0000000001", "spotify-id"),
        Guid.NewGuid(), 0, DateTimeOffset.Parse("2026-10-02T12:00:00Z"));
}

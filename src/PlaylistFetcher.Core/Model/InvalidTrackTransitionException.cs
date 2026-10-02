namespace PlaylistFetcher.Core.Model;

public sealed class InvalidTrackTransitionException(TrackState from, TrackState to)
    : InvalidOperationException($"Transition interdite : {from} → {to}.")
{
    public TrackState From { get; } = from;
    public TrackState To { get; } = to;
}

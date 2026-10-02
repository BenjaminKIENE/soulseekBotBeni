namespace PlaylistFetcher.Core.Model;

public enum TrackState
{
    Pending,
    Searching,
    Matched,
    Downloading,
    Tagging,
    Done,
    Failed,
    NeedsReview,
}

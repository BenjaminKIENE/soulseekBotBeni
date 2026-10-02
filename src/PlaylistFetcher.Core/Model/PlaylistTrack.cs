namespace PlaylistFetcher.Core.Model;

/// <summary>Un titre au sein d'une playlist, avec son état de traitement.</summary>
public sealed class PlaylistTrack
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PlaylistId { get; init; }
    public int Position { get; init; }

    public required string Title { get; init; }
    public required List<string> Artists { get; init; }
    public required string Album { get; init; }
    public TimeSpan Duration { get; init; }
    public string? Isrc { get; init; }
    public string? SourceId { get; init; }

    public TrackState State { get; private set; } = TrackState.Pending;
    public DateTimeOffset StateChangedAt { get; private set; }
    public string? StateReason { get; private set; }

    public static PlaylistTrack FromTrack(Track track, Guid playlistId, int position, DateTimeOffset now) => new()
    {
        PlaylistId = playlistId,
        Position = position,
        Title = track.Title,
        Artists = [.. track.Artists],
        Album = track.Album,
        Duration = track.Duration,
        Isrc = track.Isrc,
        SourceId = track.SourceId,
        StateChangedAt = now,
    };

    /// <summary>Change l'état si la transition est autorisée, sinon lève <see cref="InvalidTrackTransitionException"/>.</summary>
    public void TransitionTo(TrackState next, DateTimeOffset now, string? reason = null)
    {
        if (!TrackStateMachine.CanTransition(State, next))
            throw new InvalidTrackTransitionException(State, next);

        State = next;
        StateChangedAt = now;
        StateReason = reason;
    }
}

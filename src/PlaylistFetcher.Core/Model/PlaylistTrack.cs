using PlaylistFetcher.Core.Matching;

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

    // Candidat retenu (ou meilleur candidat, pour un titre à vérifier).
    public string? MatchSource { get; private set; }
    public string? MatchId { get; private set; }
    public string? MatchTitle { get; private set; }
    public string? MatchQuality { get; private set; }
    public double? MatchScore { get; private set; }

    /// <summary>Fichier téléchargé.</summary>
    public string? FilePath { get; private set; }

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

    public Track ToTrack() => new(Title, Artists, Album, Duration, Isrc, SourceId);

    /// <summary>Change l'état si la transition est autorisée, sinon lève <see cref="InvalidTrackTransitionException"/>.</summary>
    public void TransitionTo(TrackState next, DateTimeOffset now, string? reason = null)
    {
        if (!TrackStateMachine.CanTransition(State, next))
            throw new InvalidTrackTransitionException(State, next);

        State = next;
        StateChangedAt = now;
        StateReason = reason;
    }

    public void SetMatch(MatchResult match)
    {
        MatchSource = match.Candidate.Source;
        MatchId = match.Candidate.Id;
        MatchTitle = match.Candidate.Title;
        MatchQuality = match.Candidate.QualityLabel;
        MatchScore = match.Score;
    }

    public void SetDownloaded(string filePath, string formatLabel)
    {
        FilePath = filePath;
        MatchQuality = formatLabel;
    }

    public void ClearMatch()
    {
        MatchSource = MatchId = MatchTitle = MatchQuality = FilePath = null;
        MatchScore = null;
    }
}

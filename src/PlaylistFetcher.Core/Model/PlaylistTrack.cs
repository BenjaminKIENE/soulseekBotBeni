using PlaylistFetcher.Core.Matching;

namespace PlaylistFetcher.Core.Model;

/// <summary>Un titre au sein d'une playlist, avec son état de traitement.</summary>
public sealed class PlaylistTrack
{
    /// <summary>Candidats conservés pour la validation manuelle.</summary>
    public const int MaxReviewCandidates = 10;

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PlaylistId { get; init; }
    public int Position { get; init; }

    public required string Title { get; init; }
    public required List<string> Artists { get; init; }
    public required string Album { get; init; }
    public TimeSpan Duration { get; init; }
    public string? Isrc { get; private set; }
    public string? SourceId { get; init; }

    // Métadonnées d'album, utilisées pour les tags.
    public List<string> AlbumArtists { get; private set; } = [];
    public int? Year { get; private set; }
    public int? TrackNumber { get; private set; }
    public int? DiscNumber { get; private set; }
    public string? CoverUrl { get; private set; }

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

    /// <summary>Meilleurs candidats, par score décroissant, quand le titre est à vérifier.</summary>
    public List<ReviewCandidate> ReviewCandidates { get; private set; } = [];

    /// <summary>Candidat choisi à la main : le traitement le télécharge directement, sans recherche.</summary>
    public ReviewCandidate? ChosenCandidate { get; private set; }

    public static PlaylistTrack FromTrack(Track track, Guid playlistId, int position, DateTimeOffset now)
    {
        var playlistTrack = new PlaylistTrack
        {
            PlaylistId = playlistId,
            Position = position,
            Title = track.Title,
            Artists = [.. track.Artists],
            Album = track.Album,
            Duration = track.Duration,
            SourceId = track.SourceId,
            StateChangedAt = now,
        };
        playlistTrack.UpdateMetadata(track);
        return playlistTrack;
    }

    public Track ToTrack() => new(Title, Artists, Album, Duration, Isrc, SourceId)
    {
        AlbumArtists = AlbumArtists,
        Year = Year,
        TrackNumber = TrackNumber,
        DiscNumber = DiscNumber,
        CoverUrl = CoverUrl,
    };

    /// <summary>Complète les métadonnées d'album depuis la source (ré-import pour mettre à jour les tags).</summary>
    public void UpdateMetadata(Track track)
    {
        Isrc = track.Isrc ?? Isrc;
        AlbumArtists = [.. track.AlbumArtists];
        Year = track.Year;
        TrackNumber = track.TrackNumber;
        DiscNumber = track.DiscNumber;
        CoverUrl = track.CoverUrl;
    }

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

    public void SetReviewCandidates(IEnumerable<MatchResult> results) =>
        ReviewCandidates = results
            .OrderByDescending(r => r.Score)
            .Take(MaxReviewCandidates)
            .Select(ReviewCandidate.From)
            .ToList();

    /// <summary>Retient un candidat à la main ; le titre repart en attente pour être téléchargé.</summary>
    public void Choose(ReviewCandidate candidate, DateTimeOffset now)
    {
        TransitionTo(TrackState.Pending, now, "choix manuel");
        ChosenCandidate = candidate;
    }

    public void ClearMatch()
    {
        MatchSource = MatchId = MatchTitle = MatchQuality = FilePath = null;
        MatchScore = null;
        ChosenCandidate = null;
        ReviewCandidates = [];
    }
}

using PlaylistFetcher.Core.Matching;

namespace PlaylistFetcher.Core.Model;

/// <summary>Candidat noté, conservé pour la validation manuelle (écran « À vérifier »).</summary>
public sealed record ReviewCandidate(
    string Source,
    string Id,
    string Title,
    string? Context,
    int? DurationSeconds,
    AudioQuality Quality,
    string QualityLabel,
    string? PeerUsername,
    bool? HasFreeSlot,
    int? QueueLength,
    int? UploadSpeed,
    long? Size,
    double Score,
    IReadOnlyList<string> Notes)
{
    public static ReviewCandidate From(MatchResult match)
    {
        var c = match.Candidate;
        return new ReviewCandidate(
            c.Source, c.Id, c.Title, c.Context,
            c.Duration is { } d ? (int)Math.Round(d.TotalSeconds) : null,
            c.Quality, c.QualityLabel,
            c.Peer?.Username, c.Peer?.HasFreeSlot, c.Peer?.QueueLength, c.Peer?.UploadSpeed,
            c.Size, match.Score, match.Notes);
    }

    public Candidate ToCandidate() => new(
        Source, Id, Title, Context,
        DurationSeconds is { } s ? TimeSpan.FromSeconds(s) : null,
        Quality, QualityLabel,
        PeerUsername is null ? null : new PeerInfo(PeerUsername, HasFreeSlot ?? false, QueueLength ?? 0, UploadSpeed ?? 0),
        Size);

    public MatchResult ToMatchResult() => new(ToCandidate(), Score, Notes);
}

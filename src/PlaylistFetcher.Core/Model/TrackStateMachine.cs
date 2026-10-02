namespace PlaylistFetcher.Core.Model;

/// <summary>
/// Transitions autorisées d'un titre.
/// Chemin nominal : Pending → Searching → Matched → Downloading → Tagging → Done.
/// Les états « en cours » (Searching, Matched, Downloading, Tagging) peuvent revenir à Pending
/// pour la reprise après un arrêt de l'application.
/// </summary>
public static class TrackStateMachine
{
    private static readonly Dictionary<TrackState, TrackState[]> Allowed = new()
    {
        [TrackState.Pending] = [TrackState.Searching],
        [TrackState.Searching] = [TrackState.Matched, TrackState.NeedsReview, TrackState.Failed, TrackState.Pending],
        [TrackState.Matched] = [TrackState.Downloading, TrackState.Pending],
        // Échec d'une source : nouvelle recherche (repli Soulseek → YouTube) ou échec définitif.
        // Échec du candidat choisi à la main : retour à la vérification.
        [TrackState.Downloading] = [TrackState.Tagging, TrackState.Searching, TrackState.Failed, TrackState.Pending, TrackState.NeedsReview],
        [TrackState.Tagging] = [TrackState.Done, TrackState.Failed, TrackState.Pending],
        [TrackState.Done] = [],
        // Relance manuelle.
        [TrackState.Failed] = [TrackState.Pending],
        // Choix d'un candidat, recherche manuelle, « Ignorer ce titre », ou relance complète.
        [TrackState.NeedsReview] = [TrackState.Matched, TrackState.Searching, TrackState.Failed, TrackState.Pending],
    };

    public static bool CanTransition(TrackState from, TrackState to) => Allowed[from].Contains(to);

    public static IReadOnlyList<TrackState> NextStates(TrackState from) => Allowed[from];
}

using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Pipeline;
using PlaylistFetcher.Core.Settings;
using PlaylistFetcher.Infrastructure.Youtube;

namespace PlaylistFetcher.Api.Endpoints;

/// <param name="Index">Position dans la liste des candidats : identifiant à renvoyer pour « Choisir ».</param>
/// <param name="PreviewUrl">Écoute possible (YouTube) ; null pour Soulseek.</param>
public sealed record ReviewCandidateDto(
    int Index,
    string Source,
    string Title,
    string? Context,
    string FileName,
    int? DurationSeconds,
    string QualityLabel,
    string? PeerUsername,
    bool? HasFreeSlot,
    int? QueueLength,
    int? UploadSpeed,
    double Score,
    IReadOnlyList<string> Notes,
    string? PreviewUrl);

public sealed record ReviewItemDto(
    Guid TrackId,
    Guid PlaylistId,
    string PlaylistName,
    string Title,
    IReadOnlyList<string> Artists,
    string Album,
    int DurationSeconds,
    string? Isrc,
    string? StateReason,
    double Threshold,
    IReadOnlyList<ReviewCandidateDto> Candidates);

public sealed record ChooseRequest(int Index);

public sealed record ManualSearchRequest(string Query);

public static class ReviewEndpoints
{
    public static void MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/review", async (IPlaylistRepository repository, ISettingsStore settings, CancellationToken ct) =>
        {
            var threshold = (await settings.GetAsync(ct)).MatchThreshold;
            var items = await repository.ListNeedingReviewAsync(ct);
            return items.Select(i => ToDto(i.Track, i.PlaylistName, threshold)).ToList();
        });

        app.MapGet("/api/review/count", async (IPlaylistRepository repository, CancellationToken ct) =>
            new { count = (await repository.ListNeedingReviewAsync(ct)).Count });

        var tracks = app.MapGroup("/api/tracks/{id:guid}");

        tracks.MapPost("/choose", async (Guid id, ChooseRequest request, IPlaylistRepository repository,
            IDownloadQueue queue, ITrackEvents events, TimeProvider time, CancellationToken ct) =>
        {
            if (await LoadReviewTrackAsync(id, repository, ct) is not { } track)
                return Results.NotFound();
            if (request.Index < 0 || request.Index >= track.ReviewCandidates.Count)
                return Results.BadRequest(new { title = "Candidat inconnu." });

            track.Choose(track.ReviewCandidates[request.Index], time.GetUtcNow());
            await repository.SaveChangesAsync(ct);
            await events.TrackChangedAsync(track, ct);
            queue.Wake();
            return Results.NoContent();
        });

        tracks.MapPost("/ignore", async (Guid id, IPlaylistRepository repository, ITrackEvents events,
            TimeProvider time, CancellationToken ct) =>
        {
            if (await LoadReviewTrackAsync(id, repository, ct) is not { } track)
                return Results.NotFound();

            track.TransitionTo(TrackState.Failed, time.GetUtcNow(), "ignoré");
            await repository.SaveChangesAsync(ct);
            await events.TrackChangedAsync(track, ct);
            return Results.NoContent();
        });

        tracks.MapPost("/search", async (Guid id, ManualSearchRequest request, IPlaylistRepository repository,
            TrackPipeline pipeline, ISettingsStore settingsStore, ITrackEvents events, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Query))
                return Results.BadRequest(new { title = "Saisissez une recherche." });
            if (await repository.GetTrackAsync(id, ct) is not { } found || found.Track.State != TrackState.NeedsReview)
                return Results.NotFound();

            var settings = await settingsStore.GetAsync(ct);
            IReadOnlyList<Core.Matching.MatchResult> results;
            try
            {
                results = await pipeline.SearchManuallyAsync(found.Track, request.Query, settings, ct);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(title: ex.Message, statusCode: StatusCodes.Status502BadGateway);
            }

            found.Track.SetReviewCandidates(results);
            await repository.SaveChangesAsync(ct);
            await events.TrackChangedAsync(found.Track, ct);
            return Results.Ok(ToDto(found.Track, found.PlaylistName, settings.MatchThreshold));
        });
    }

    private static async Task<PlaylistTrack?> LoadReviewTrackAsync(Guid id, IPlaylistRepository repository, CancellationToken ct) =>
        await repository.GetTrackAsync(id, ct) is { } found && found.Track.State == TrackState.NeedsReview ? found.Track : null;

    private static ReviewItemDto ToDto(PlaylistTrack t, string playlistName, double threshold) => new(
        t.Id, t.PlaylistId, playlistName, t.Title, t.Artists, t.Album,
        (int)Math.Round(t.Duration.TotalSeconds), t.Isrc, t.StateReason, threshold,
        t.ReviewCandidates.Select((c, i) => new ReviewCandidateDto(
            i, c.Source, c.Title, c.Context, FileNameOf(c), c.DurationSeconds, c.QualityLabel,
            c.PeerUsername, c.HasFreeSlot, c.QueueLength, c.UploadSpeed, c.Score, c.Notes,
            c.Source == YoutubeProvider.SourceName ? $"https://www.youtube.com/watch?v={c.Id}" : null)).ToList());

    /// <summary>Soulseek : nom du fichier partagé (comme sur la maquette) ; YouTube : titre de la vidéo.</summary>
    private static string FileNameOf(ReviewCandidate c) =>
        c.Source == YoutubeProvider.SourceName ? c.Title : c.Id.Split('\\', '/')[^1];
}

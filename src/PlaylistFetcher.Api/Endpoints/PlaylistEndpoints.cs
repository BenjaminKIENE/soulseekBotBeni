using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Api.Endpoints;

public sealed record ImportPlaylistRequest(string Link);

/// <summary>Décompte par catégorie d'affichage (cartes de l'écran File d'attente).</summary>
public sealed record StateCounts(int Done, int InProgress, int NeedsReview, int Failed, int Pending);

public sealed record PlaylistSummaryDto(Guid Id, string Name, DateTimeOffset ImportedAt, int TrackCount, StateCounts Counts);

public sealed record TrackDto(
    Guid Id,
    int Position,
    string Title,
    IReadOnlyList<string> Artists,
    string Album,
    int DurationSeconds,
    string? Isrc,
    TrackState State,
    string? StateReason);

public sealed record PlaylistDetailDto(
    Guid Id,
    string Name,
    string? Owner,
    string SourceUrl,
    DateTimeOffset ImportedAt,
    StateCounts Counts,
    IReadOnlyList<TrackDto> Tracks);

public sealed record ImportPlaylistResponse(PlaylistDetailDto Playlist, bool AlreadyImported);

public static class PlaylistEndpoints
{
    public static void MapPlaylistEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/playlists");

        group.MapGet("/", async (IPlaylistRepository repository, CancellationToken ct) =>
            (await repository.ListAsync(ct))
                .Select(s => new PlaylistSummaryDto(s.Id, s.Name, s.ImportedAt, s.TrackCount, Count(s.CountsByState)))
                .ToList());

        group.MapGet("/{id:guid}", async (Guid id, IPlaylistRepository repository, CancellationToken ct) =>
            await repository.GetAsync(id, ct) is { } playlist
                ? Results.Ok(ToDetail(playlist))
                : Results.NotFound());

        group.MapPost("/", async (ImportPlaylistRequest request, PlaylistImporter importer, CancellationToken ct) =>
        {
            var result = await importer.ImportAsync(request.Link, ct);
            var body = new ImportPlaylistResponse(ToDetail(result.Playlist), result.AlreadyImported);
            return result.AlreadyImported
                ? Results.Ok(body)
                : Results.Created($"/api/playlists/{result.Playlist.Id}", body);
        });
    }

    private static PlaylistDetailDto ToDetail(Playlist p) => new(
        p.Id,
        p.Name,
        p.Owner,
        p.SourceUrl,
        p.ImportedAt,
        Count(p.Tracks.GroupBy(t => t.State).ToDictionary(g => g.Key, g => g.Count())),
        p.Tracks.OrderBy(t => t.Position).Select(t => new TrackDto(
            t.Id, t.Position, t.Title, t.Artists, t.Album, (int)Math.Round(t.Duration.TotalSeconds),
            t.Isrc, t.State, t.StateReason)).ToList());

    private static StateCounts Count(IReadOnlyDictionary<TrackState, int> byState)
    {
        int Get(params TrackState[] states) => states.Sum(s => byState.GetValueOrDefault(s));
        return new StateCounts(
            Done: Get(TrackState.Done),
            InProgress: Get(TrackState.Searching, TrackState.Matched, TrackState.Downloading, TrackState.Tagging),
            NeedsReview: Get(TrackState.NeedsReview),
            Failed: Get(TrackState.Failed),
            Pending: Get(TrackState.Pending));
    }
}

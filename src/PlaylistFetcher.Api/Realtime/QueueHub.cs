using Microsoft.AspNetCore.SignalR;
using PlaylistFetcher.Api.Endpoints;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Pipeline;

namespace PlaylistFetcher.Api.Realtime;

/// <summary>Hub de suivi de la file : le serveur pousse, le client écoute seulement.</summary>
public sealed class QueueHub : Hub
{
    public const string Path = "/hubs/queue";
}

public sealed record TrackChangedMessage(Guid PlaylistId, TrackDto Track);

public sealed record TrackProgressMessage(Guid PlaylistId, Guid TrackId, int? Percent, string? Status);

public sealed record PlaylistChangedMessage(Guid PlaylistId);

public sealed class SignalRTrackEvents(IHubContext<QueueHub> hub) : ITrackEvents
{
    public Task TrackChangedAsync(PlaylistTrack track, CancellationToken ct) =>
        hub.Clients.All.SendAsync("trackChanged", new TrackChangedMessage(track.PlaylistId, TrackDto.From(track)), ct);

    public Task ProgressAsync(Guid playlistId, Guid trackId, int? percent, string? status, CancellationToken ct) =>
        hub.Clients.All.SendAsync("trackProgress", new TrackProgressMessage(playlistId, trackId, percent, status), ct);

    public Task PlaylistChangedAsync(Guid playlistId, CancellationToken ct) =>
        hub.Clients.All.SendAsync("playlistChanged", new PlaylistChangedMessage(playlistId), ct);
}

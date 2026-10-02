using PlaylistFetcher.Infrastructure.Soulseek;

namespace PlaylistFetcher.Api.Endpoints;

public static class SoulseekEndpoints
{
    public static void MapSoulseekEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/soulseek/status", (SoulseekSession session) => Results.Ok(session.Status));
    }
}

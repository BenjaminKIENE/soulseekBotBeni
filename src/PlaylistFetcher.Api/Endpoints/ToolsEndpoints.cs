using PlaylistFetcher.Infrastructure.Processes;

namespace PlaylistFetcher.Api.Endpoints;

public static class ToolsEndpoints
{
    public static void MapToolsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/tools/status", async (ToolsStatus tools, CancellationToken ct) =>
            Results.Ok(await tools.GetAsync(ct)));
    }
}

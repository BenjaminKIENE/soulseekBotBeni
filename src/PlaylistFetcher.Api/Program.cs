using PlaylistFetcher.Api.Endpoints;
using PlaylistFetcher.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure();

var app = builder.Build();

app.Services.MigrateDatabase();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapSettingsEndpoints();

app.Run();

using System.Text.Json.Serialization;
using PlaylistFetcher.Api.Endpoints;
using PlaylistFetcher.Api.ErrorHandling;
using PlaylistFetcher.Core;
using PlaylistFetcher.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddInfrastructure();
builder.Services.AddScoped<PlaylistImporter>();

var app = builder.Build();

app.Services.MigrateDatabase();

app.UseExceptionHandler();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapSettingsEndpoints();
app.MapSpotifyEndpoints();
app.MapPlaylistEndpoints();

app.Run();

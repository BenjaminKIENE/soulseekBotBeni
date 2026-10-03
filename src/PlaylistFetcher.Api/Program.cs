using System.Text.Json.Serialization;
using PlaylistFetcher.Api.Endpoints;
using PlaylistFetcher.Api.ErrorHandling;
using PlaylistFetcher.Api.Realtime;
using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Pipeline;
using PlaylistFetcher.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Valeurs par défaut indépendantes d'appsettings.json : l'exécutable publié (sidecar Tauri) est livré seul.
// Le port est imposé par la redirect URI Spotify (http://127.0.0.1:5543/callback).
if (string.IsNullOrEmpty(builder.Configuration["urls"]))
    builder.WebHost.UseUrls("http://127.0.0.1:5543");
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddInfrastructure();
builder.Services.AddSingleton<ITrackEvents, SignalRTrackEvents>();
builder.Services.AddScoped<PlaylistImporter>();
builder.Services.AddScoped<PlaylistRetagger>();

var app = builder.Build();

app.Services.MigrateDatabase();

app.UseExceptionHandler();

// Front Angular compilé dans wwwroot (cd src/web && npm run build). En développement : ng serve + proxy.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapSettingsEndpoints();
app.MapSpotifyEndpoints();
app.MapPlaylistEndpoints();
app.MapToolsEndpoints();
app.MapSoulseekEndpoints();
app.MapReviewEndpoints();
app.MapPlaylistFileEndpoints();
app.MapBrowserEndpoints();
app.MapHub<QueueHub>(QueueHub.Path);

// Routes du front (/import, /queue/…) : renvoyer index.html, sauf pour l'API.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

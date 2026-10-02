using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Infrastructure.Processes;

namespace PlaylistFetcher.Infrastructure.Youtube;

public sealed class SourceDownloadException(string message) : Exception(message);

/// <summary>
/// Provider YouTube via yt-dlp (options vérifiées sur yt-dlp 2026.08.19).
/// Audio natif sans réencodage : M4A/AAC si disponible, sinon la meilleure piste audio (Opus en général).
/// </summary>
public sealed class YoutubeProvider(ProcessRunner runner, ILogger<YoutubeProvider> logger) : ISourceProvider
{
    public const string SourceName = "YouTube";
    private const string Executable = "yt-dlp";
    private const int SearchResults = 5;
    private const string ProgressPrefix = "PFPROGRESS ";
    private const string FilePrefix = "PFFILE ";
    private const string FormatPrefix = "PFFORMAT ";

    /// <summary>
    /// Options communes. « no-certifi » : utiliser le magasin de certificats de Windows plutôt que celui
    /// embarqué par yt-dlp, indispensable quand un antivirus inspecte le HTTPS (Norton…).
    /// </summary>
    private static readonly string[] CommonArguments = ["--ignore-config", "--no-warnings", "--compat-options", "no-certifi"];

    public string Name => SourceName;

    public bool IsFallback => true;

    public int MaxDownloadAttempts => 2;

    public async Task<IReadOnlyList<Candidate>> SearchAsync(Track track, CancellationToken ct)
    {
        var query = $"{string.Join(" ", track.Artists.Take(2))} {track.Title}".Trim();
        var lines = new List<string>();

        var result = await runner.RunAsync(
            Executable,
            [.. CommonArguments, "--flat-playlist", "-j", $"ytsearch{SearchResults}:{query}"],
            lines.Add,
            ct);
        if (result.ExitCode != 0)
            throw new SourceDownloadException($"Recherche YouTube impossible : {LastError(result)}");

        var candidates = new List<Candidate>();
        foreach (var line in lines)
        {
            try
            {
                using var json = JsonDocument.Parse(line);
                if (ParseSearchEntry(json.RootElement) is { } candidate)
                    candidates.Add(candidate);
            }
            catch (JsonException ex)
            {
                logger.LogDebug(ex, "Ligne yt-dlp ignorée : {Line}", line);
            }
        }
        return candidates;
    }

    public async Task<DownloadResult> DownloadAsync(
        Candidate candidate,
        string destinationWithoutExtension,
        IProgress<DownloadProgress> progress,
        CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationWithoutExtension)!);

        string? filePath = null;
        string? format = null;
        // « % » introduit un champ dans les modèles de sortie de yt-dlp : on l'échappe dans le chemin.
        var outputTemplate = destinationWithoutExtension.Replace("%", "%%") + ".%(ext)s";

        var result = await runner.RunAsync(
            Executable,
            [
                .. CommonArguments,
                "--no-playlist",
                "-f", "bestaudio[ext=m4a]/bestaudio",
                "-x",
                "--progress", "--newline",
                "--progress-template", $"download:{ProgressPrefix}%(progress.downloaded_bytes)s %(progress.total_bytes)s %(progress.total_bytes_estimate)s",
                "--print", $"before_dl:{FormatPrefix}%(acodec)s %(abr)s",
                "--print", $"after_move:{FilePrefix}%(filepath)s",
                "--no-simulate",
                "--no-mtime",
                "-o", outputTemplate,
                $"https://www.youtube.com/watch?v={candidate.Id}",
            ],
            line =>
            {
                if (line.StartsWith(ProgressPrefix, StringComparison.Ordinal))
                {
                    if (ParseProgress(line[ProgressPrefix.Length..]) is { } percent)
                        progress.Report(new DownloadProgress(percent));
                }
                else if (line.StartsWith(FilePrefix, StringComparison.Ordinal))
                    filePath = line[FilePrefix.Length..].Trim();
                else if (line.StartsWith(FormatPrefix, StringComparison.Ordinal))
                    format = FormatLabel(line[FormatPrefix.Length..]);
            },
            ct);

        if (result.ExitCode != 0)
            throw new SourceDownloadException($"Téléchargement YouTube échoué : {LastError(result)}");
        if (filePath is null || !File.Exists(filePath))
            throw new SourceDownloadException("yt-dlp n'a pas indiqué de fichier final.");

        progress.Report(new DownloadProgress(100));
        return new DownloadResult(filePath, format ?? "YouTube");
    }

    private static Candidate? ParseSearchEntry(JsonElement entry)
    {
        if (!entry.TryGetProperty("id", out var id) || id.GetString() is not { Length: > 0 } videoId)
            return null;
        if (entry.TryGetProperty("live_status", out var live) && live.GetString() is "is_live" or "is_upcoming")
            return null;

        var title = entry.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
        var uploader = entry.TryGetProperty("channel", out var c) && c.GetString() is { } channel
            ? channel
            : entry.TryGetProperty("uploader", out var u) ? u.GetString() : null;
        TimeSpan? duration = entry.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number
            ? TimeSpan.FromSeconds(d.GetDouble())
            : null;

        return new Candidate(SourceName, videoId, title, uploader, duration, AudioQuality.Other, SourceName);
    }

    /// <summary>« 1024 3823321 NA » : octets reçus, total connu, total estimé.</summary>
    private static double? ParseProgress(string values)
    {
        var parts = values.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var downloaded))
            return null;

        var total = double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var known) ? known
            : double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var estimate) ? estimate
            : 0;
        return total > 0 ? Math.Clamp(downloaded / total * 100, 0, 100) : null;
    }

    /// <summary>« mp4a.40.2 129.498 » → « AAC 129 » ; « opus 160 » → « Opus 160 ».</summary>
    private static string FormatLabel(string values)
    {
        var parts = values.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var codec = parts.ElementAtOrDefault(0) ?? "";
        var name = codec.StartsWith("mp4a", StringComparison.OrdinalIgnoreCase) ? "AAC"
            : codec.Equals("opus", StringComparison.OrdinalIgnoreCase) ? "Opus"
            : codec.ToUpperInvariant();
        return double.TryParse(parts.ElementAtOrDefault(1), NumberStyles.Float, CultureInfo.InvariantCulture, out var bitrate)
            ? $"{name} {Math.Round(bitrate)}"
            : name;
    }

    private static string LastError(ProcessResult result) =>
        result.StandardError.LastOrDefault(l => l.Contains("ERROR", StringComparison.Ordinal))
        ?? result.StandardError.LastOrDefault()
        ?? $"code de sortie {result.ExitCode}";
}

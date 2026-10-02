namespace PlaylistFetcher.Infrastructure.Processes;

public sealed record ToolStatus(string Name, bool Found, string? Version);

/// <summary>Détecte les outils externes attendus dans le PATH (yt-dlp, ffmpeg).</summary>
public sealed class ToolsStatus(ProcessRunner runner)
{
    public async Task<IReadOnlyList<ToolStatus>> GetAsync(CancellationToken ct) =>
    [
        await ProbeAsync("yt-dlp", ["--version"], ct),
        await ProbeAsync("ffmpeg", ["-version"], ct),
    ];

    private async Task<ToolStatus> ProbeAsync(string executable, string[] arguments, CancellationToken ct)
    {
        string? firstLine = null;
        try
        {
            var result = await runner.RunAsync(executable, arguments, line => firstLine ??= line, ct);
            return new ToolStatus(executable, result.ExitCode == 0, ExtractVersion(executable, firstLine));
        }
        catch (ExecutableNotFoundException)
        {
            return new ToolStatus(executable, false, null);
        }
    }

    // « ffmpeg version 9.0.1-essentials_build-… Copyright … » → « 9.0.1-essentials_build-… »
    private static string? ExtractVersion(string executable, string? line) =>
        executable == "ffmpeg" && line?.Split(' ') is [_, "version", var version, ..] ? version : line?.Trim();
}

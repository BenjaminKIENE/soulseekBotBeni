using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace PlaylistFetcher.Infrastructure.Processes;

public sealed record ProcessResult(int ExitCode, IReadOnlyList<string> StandardError);

/// <summary>Lance un exécutable du PATH et transmet sa sortie standard ligne par ligne.</summary>
public sealed class ProcessRunner
{
    /// <exception cref="ExecutableNotFoundException">L'exécutable est introuvable dans le PATH.</exception>
    public async Task<ProcessResult> RunAsync(
        string executable,
        IEnumerable<string> arguments,
        Action<string>? onOutputLine,
        CancellationToken ct)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        // Force yt-dlp (Python) à écrire en UTF-8 même redirigé.
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";
        startInfo.Environment["PYTHONUTF8"] = "1";

        using var process = new Process { StartInfo = startInfo };
        var errors = new List<string>();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) onOutputLine?.Invoke(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (errors) errors.Add(e.Data); };

        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            throw new ExecutableNotFoundException(executable, ex);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }

        // Vide les derniers événements de sortie asynchrones.
        process.WaitForExit();
        lock (errors)
            return new ProcessResult(process.ExitCode, errors.ToList());
    }
}

public sealed class ExecutableNotFoundException(string executable, Exception inner)
    : Exception($"« {executable} » est introuvable : installez-le et ajoutez-le au PATH.", inner)
{
    public string Executable { get; } = executable;
}

// Cinema OS Phase X · KAN-26 (Story 1) — ffmpeg process runner (production).
//
// Thin wrapper over System.Diagnostics.Process. Captures stderr so failures
// surface with the actual ffmpeg log line, never a silent skip.

using System.Diagnostics;
using System.Text;

namespace OrchestratorService.Services.FirstMovie;

public sealed class FfmpegRunner : IFfmpegRunner
{
    private readonly ILogger<FfmpegRunner> _log;
    private readonly string _binary;

    public FfmpegRunner(ILogger<FfmpegRunner> log, IConfiguration cfg)
    {
        _log = log;
        // Allow operator override (e.g. Windows full path) but default to the
        // PATH-resolved name so docker / linux just works.
        _binary = cfg["FirstMovie:FfmpegBinary"] ?? "ffmpeg";
    }

    public async Task RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _binary,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var a in arguments) psi.ArgumentList.Add(a);

        using var p = new Process { StartInfo = psi };
        var stderr = new StringBuilder();
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };

        if (!p.Start())
            throw new InvalidOperationException($"Failed to start ffmpeg ('{_binary}').");
        p.BeginErrorReadLine();
        // We don't need stdout but read it to keep the pipe drained.
        _ = p.StandardOutput.ReadToEndAsync(ct);

        await p.WaitForExitAsync(ct).ConfigureAwait(false);
        if (p.ExitCode != 0)
        {
            _log.LogError("ffmpeg exited {Code}; stderr tail: {Err}", p.ExitCode, Tail(stderr.ToString()));
            throw new InvalidOperationException($"ffmpeg exited {p.ExitCode}: {Tail(stderr.ToString())}");
        }
    }

    private static string Tail(string s, int max = 1024)
        => s.Length <= max ? s : s[^max..];
}

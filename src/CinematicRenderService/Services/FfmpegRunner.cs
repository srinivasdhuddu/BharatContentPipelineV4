using System.Diagnostics;
using Microsoft.Extensions.Configuration;

namespace CinematicRenderService.Services;

public sealed record FfmpegResult(int ExitCode, string Stdout, string Stderr, TimeSpan Elapsed);

public interface IFfmpegRunner
{
    Task<FfmpegResult> RunAsync(IReadOnlyList<string> args, CancellationToken ct);
}

public sealed class ProcessFfmpegRunner : IFfmpegRunner
{
    private readonly IConfiguration _cfg;
    public ProcessFfmpegRunner(IConfiguration cfg) => _cfg = cfg;

    public async Task<FfmpegResult> RunAsync(IReadOnlyList<string> args, CancellationToken ct)
    {
        var ffmpeg = _cfg.GetValue("Render:FfmpegPath", "ffmpeg")!;
        var psi = new ProcessStartInfo
        {
            FileName = ffmpeg,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        var sw = Stopwatch.StartNew();
        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        proc.Start();

        var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);
        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        sw.Stop();

        return new FfmpegResult(proc.ExitCode, stdout, stderr, sw.Elapsed);
    }
}

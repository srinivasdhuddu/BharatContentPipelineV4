// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) — real
// System.Diagnostics.Process based ffmpeg runner.
//
// HONEST SCOPE (charter #12):
//   - This runner spawns the actual ffmpeg binary on the host.
//     It is gated behind the RUN_FFMPEG_LAB=1 environment flag in
//     the integration test suite so the standard charter-filter
//     run does NOT depend on a host ffmpeg install.
//   - Path resolution: env var FFMPEG_PATH wins, else literal
//     "ffmpeg" (relies on PATH).
//   - We capture stderr only on non-zero exit for diagnostic
//     purposes; success path produces zero log noise.

using System.Diagnostics;

namespace SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

/// <summary>
/// Sealed real-process runner. Reason-trace
/// Ns = <c>cinema.dev.tierA.ffmpeg.run</c>.
/// </summary>
public sealed class ProcessFfmpegRunner : IFfmpegProcessRunner
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.ffmpeg.run";

    private readonly string _ffmpegExecutable;

    /// <summary>
    /// Resolves ffmpeg path. Prefers <c>FFMPEG_PATH</c> env var,
    /// falls back to literal <c>"ffmpeg"</c> (PATH lookup).
    /// </summary>
    public ProcessFfmpegRunner()
        : this(Environment.GetEnvironmentVariable("FFMPEG_PATH")
            ?? "ffmpeg") { }

    /// <summary>Test-overridable ctor.</summary>
    public ProcessFfmpegRunner(string ffmpegExecutable)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ffmpegExecutable);
        _ffmpegExecutable = ffmpegExecutable;
    }

    public FfmpegRunResult Run(FfmpegInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);

        var psi = new ProcessStartInfo
        {
            FileName = _ffmpegExecutable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var a in invocation.Args)
        {
            psi.ArgumentList.Add(a);
        }

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException(
                $"{Ns}.spawn-failed.exec={_ffmpegExecutable}");
        var stderr = proc.StandardError.ReadToEnd();
        _ = proc.StandardOutput.ReadToEnd();
        proc.WaitForExit();

        var outPath = invocation.Args[^1];
        var bytes = System.IO.File.Exists(outPath)
            ? new System.IO.FileInfo(outPath).Length
            : 0L;

        var reason = proc.ExitCode == 0
            ? $"{Ns}.ok.exit=0.bytes={bytes}.out={invocation.OutputFileName}"
            : $"{Ns}.fail.exit={proc.ExitCode}.bytes={bytes}." +
              $"out={invocation.OutputFileName}." +
              $"stderr-prefix={Truncate(stderr, 96)}";

        return new FfmpegRunResult(
            ExitCode: proc.ExitCode,
            OutputBytes: bytes,
            OutputPath: outPath,
            Reason: reason);
    }

    private static string Truncate(string s, int max) =>
        string.IsNullOrEmpty(s) ? string.Empty
            : s.Length <= max ? s.Replace('\n', ' ').Replace('\r', ' ')
                : s[..max].Replace('\n', ' ').Replace('\r', ' ');
}

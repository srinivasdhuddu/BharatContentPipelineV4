// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) — process
// runner contract.

namespace SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

/// <summary>
/// Spawns ffmpeg given an invocation built by
/// <see cref="FfmpegKenBurnsPlanner"/>. Tests substitute fakes;
/// only the gated <c>RUN_FFMPEG_LAB=1</c> integration test uses the
/// real <see cref="ProcessFfmpegRunner"/>.
/// </summary>
public interface IFfmpegProcessRunner
{
    /// <summary>
    /// Run the ffmpeg invocation. Returns a deterministic-shape
    /// result (exit code, output bytes, output path, reason). Throws
    /// only on infrastructure failure — non-zero exit codes are
    /// surfaced via <see cref="FfmpegRunResult.ExitCode"/>.
    /// </summary>
    FfmpegRunResult Run(FfmpegInvocation invocation);
}

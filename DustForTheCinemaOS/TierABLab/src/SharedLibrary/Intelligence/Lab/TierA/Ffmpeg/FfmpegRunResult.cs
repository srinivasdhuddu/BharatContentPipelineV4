// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) — sealed
// primary-ctor record describing the result of running ffmpeg.

namespace SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

/// <summary>
/// Outcome of one <see cref="IFfmpegProcessRunner.Run"/> call.
/// </summary>
public sealed record FfmpegRunResult(
    int ExitCode,
    long OutputBytes,
    string OutputPath,
    string Reason);

using System.IO;
using System.Threading.Tasks;

namespace SharedLibrary.Media;

/// <summary>
/// HARNESS.5 — abstraction over an FFmpeg invocation.
///
/// Production code calls into <see cref="FfmpegRunner"/> (real `ffmpeg` process).
/// The Harness substitutes <c>tests/Harness/Mocks/FfmpegShim</c> which produces a
/// 1×1 black MP4 of the correct duration in &lt;5 ms — enough for downstream code to
/// read frame count, codec, and duration from the container.
///
/// Real-FFmpeg opt-in: set <c>HARNESS_REAL_FFMPEG=1</c> before launching the harness;
/// the registration in <c>HarnessFixture</c> branches on that env var.
/// </summary>
public interface IFfmpegRunner
{
    /// <summary>
    /// Render a video using the given filter complex / inputs.  Returns the absolute path
    /// of the produced file (which equals <paramref name="outputPath"/> on success).
    /// </summary>
    Task<string> RunAsync(FfmpegInvocation invocation, System.Threading.CancellationToken ct = default);
}

/// <summary>One FFmpeg invocation captured as data — keeps the runner deterministic + testable.</summary>
public sealed record FfmpegInvocation(
    string OutputPath,
    double DurationSeconds,
    int Width = 1920,
    int Height = 1080,
    int FrameRate = 30,
    string? FilterComplex = null,
    System.Collections.Generic.IReadOnlyList<string>? Inputs = null,
    string AudioCodec = "aac",
    string VideoCodec = "h264");

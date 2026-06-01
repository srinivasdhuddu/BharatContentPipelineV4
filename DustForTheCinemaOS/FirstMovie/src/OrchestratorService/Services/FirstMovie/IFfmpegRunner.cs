// Cinema OS Phase X · KAN-26 (Story 1) — ffmpeg invocation seam.
//
// Pulled out of FirstMovieShotConcat so the concat helper is unit-testable
// without ffmpeg installed on the test host. The production wiring binds
// to FfmpegRunner; tests bind to a stub that records arguments and writes
// a deterministic placeholder mp4.

namespace OrchestratorService.Services.FirstMovie;

public interface IFfmpegRunner
{
    /// <summary>
    /// Runs the local <c>ffmpeg</c> binary with the supplied arguments.
    /// The implementation must throw if the process exits non-zero so the
    /// caller can surface the failure honestly (no silent fallback).
    /// </summary>
    Task RunAsync(IReadOnlyList<string> arguments, CancellationToken ct);
}

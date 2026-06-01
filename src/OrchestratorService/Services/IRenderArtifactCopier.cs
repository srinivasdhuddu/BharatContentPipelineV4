// VL.cog.shortcircuit.copy — Innovation 4.5c: render-artifact copier.
//
// The lifecycle-gate skip (Innovation 4.5b) synthesises a RenderReadyEvent
// so the orchestrator state machine reaches VideoReady WITHOUT actually
// rendering anything. But "VideoReady" is a lie unless the target job's
// LanguageJobOutput rows actually point at a real MP4 file.
//
// This abstraction is the bridge: copy every source-job LanguageJobOutput's
// rendered MP4 path into a target-job-keyed copy, and write the new
// VideoFilePath / VideoUrl directly so the projector picks them up.
//
// Pure interface here; the production implementation lives in
// FilesystemRenderArtifactCopier and uses System.IO.File.Copy. The unit
// tests use an in-memory fake.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace OrchestratorService.Services;

/// <summary>
/// Result of one source→target render-artifact copy operation.
/// </summary>
/// <param name="LanguagesCopied">Number of target-language outputs successfully stamped with a copied MP4.</param>
/// <param name="TotalBytesCopied">Sum of bytes written across all successful copies.</param>
/// <param name="AnyArtifactsCopied">True iff at least one copy succeeded (legacy floor — kept for telemetry).</param>
/// <param name="LanguagesMissing">Target languages that DID NOT receive a copied artifact (no source row, source file missing, copy failed, etc.). Innovation 4.5d coverage gate.</param>
/// <param name="IsCompleteCoverage">True iff every target language received a copied artifact AND at least one copy occurred. The executor's strict gate — partial coverage MUST abort the short-circuit because the synthetic RenderReadyEvent would otherwise flip Job→VideoReady with some LanguageJob outputs still pointing at null VideoFilePath.</param>
public sealed record RenderArtifactCopyResult(
    int LanguagesCopied,
    long TotalBytesCopied,
    bool AnyArtifactsCopied,
    int LanguagesMissing = 0,
    bool IsCompleteCoverage = false)
{
    public static RenderArtifactCopyResult Empty { get; } = new(0, 0, false, 0, false);
}

/// <summary>
/// Copies a previously-rendered job's video artifacts (MP4 + URL) into a
/// new target job's storage location, and updates the target's
/// LanguageJobOutput rows so the rest of the pipeline can serve the cached
/// video as if it had just been rendered fresh.
/// </summary>
public interface IRenderArtifactCopier
{
    /// <summary>
    /// Copy every source-job LanguageJobOutput's VideoFilePath into a
    /// target-job-keyed copy and persist the new VideoFilePath/VideoUrl
    /// on the target's LanguageJobOutput rows.
    /// </summary>
    /// <param name="sourceJobId">Cache hit's SourceJobId — the job whose render produced the canonical MP4(s).</param>
    /// <param name="targetJobId">The job that's short-circuiting and needs the MP4 attached.</param>
    /// <returns>
    /// Counts + flag: <see cref="RenderArtifactCopyResult.AnyArtifactsCopied"/>
    /// is true iff at least one source row had a non-null VideoFilePath
    /// AND that file existed AND copy succeeded. False means the
    /// short-circuit MUST be aborted — the executor will not publish a
    /// synthetic RenderReadyEvent without a real MP4 in place.
    /// </returns>
    Task<RenderArtifactCopyResult> CopyAsync(
        Guid sourceJobId,
        Guid targetJobId,
        CancellationToken ct = default);
}

using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Conducting;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — Orchestrator-side composition of the two
/// NarrativeService surfaces:
/// <list type="number">
///   <item><see cref="INarrativeChokepointClient.ConductAsync"/> — ADR-0012
///         chokepoint that compiles a locked plan into an
///         <see cref="ExperiencePlan"/>.</item>
///   <item><see cref="IAudienceTracePublishClient.PublishAsync"/> —
///         publishes audience traces into IntelligenceService
///         (single-writer per ADR-0010).</item>
/// </list>
///
/// <para>
/// This is the workflow shape future stage-machine code will consume. It
/// lives outside the stage graph today (no live caller in
/// <c>ContentPipelineOrchestrator</c>) so that the stage-machine insertion
/// can land as a focused follow-up that touches only the stage graph file.
/// </para>
///
/// <para>
/// Trace publication is gated by a feature flag
/// (<c>OrchestratorService:AudienceTracePublishing:Enabled</c>) — when
/// disabled, callers still get the <see cref="ExperiencePlan"/> but
/// <see cref="ConductAndTraceResult.TracesWritten"/> is 0 and
/// <see cref="ConductAndTraceResult.PublishSkipped"/> is <c>true</c>.
/// </para>
/// </summary>
public interface IConductAndTraceWorkflow
{
    Task<ConductAndTraceResult> ExecuteAsync(
        ConductAndTraceRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// Inputs to <see cref="IConductAndTraceWorkflow.ExecuteAsync"/>.
/// </summary>
/// <param name="Conduct">Standard conduct request — passed through unchanged.</param>
/// <param name="NarrativePlanId">
/// Optional Guid surrogate IntelligenceService keys traces against. When
/// <c>null</c>, the workflow derives it deterministically via
/// <see cref="INarrativePlanIdMint.Mint"/> from
/// <c>(JobId, Conduct.Plan.Id)</c> so retries dedupe at the natural
/// primary key. When non-null, MUST be non-empty.
/// </param>
/// <param name="JobId">Job correlation Guid (zero-Guid for ad-hoc).</param>
public sealed record ConductAndTraceRequest(
    ConductionRequest Conduct,
    Guid? NarrativePlanId,
    Guid JobId);

/// <summary>
/// Result of <see cref="IConductAndTraceWorkflow.ExecuteAsync"/>.
/// </summary>
/// <param name="ExperiencePlan">The render-ready experience plan from the conductor.</param>
/// <param name="TracesWritten">Number of audience-trace rows persisted (0 when skipped or failed).</param>
/// <param name="PublishSkipped"><c>true</c> when the publishing flag is disabled. Kept for back-compat;
/// new callers should branch on <see cref="PublishOutcome"/>.</param>
/// <param name="PublishOutcome">Explicit three-way outcome: skipped (gating off), published (best effort
/// completed — even with 0 rows), or failed (publisher threw and was caught per side-path posture).</param>
public sealed record ConductAndTraceResult(
    ExperiencePlan ExperiencePlan,
    int TracesWritten,
    bool PublishSkipped,
    AudienceTracePublishOutcome PublishOutcome);

/// <summary>
/// Disambiguates the two zero-write states that a single boolean cannot capture.
/// </summary>
public enum AudienceTracePublishOutcome
{
    /// <summary>Publishing flag disabled — the publisher was never called.</summary>
    Skipped = 0,

    /// <summary>Publisher ran successfully (TracesWritten reflects the count, may be 0).</summary>
    Published = 1,

    /// <summary>Publisher threw and was caught — conduct result is still authoritative (ADR-0010 side path).</summary>
    Failed = 2,
}

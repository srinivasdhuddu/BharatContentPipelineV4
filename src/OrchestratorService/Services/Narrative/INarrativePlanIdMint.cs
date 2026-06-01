using System;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — deterministic mint that derives the
/// <c>NarrativePlanId</c> Guid surrogate IntelligenceService keys traces against
/// from the durable <c>(jobId, planId)</c> pair.
///
/// <para>
/// Why this exists. Track 6/7/8 require callers to invent a Guid for
/// <c>NarrativePlanId</c>. When a job retries (Hangfire requeue, transient
/// HTTP failure mid-publish, operator replay) a freshly-invented Guid would
/// cause IntelligenceService to persist duplicate audience-trace rows for
/// the same logical plan execution. Deterministic derivation collapses
/// retries onto the same Guid so dedup happens at the natural primary-key
/// layer of <c>intel.audience_trace.narrative_plan_id</c> without any
/// outbox / read-modify-write logic.
/// </para>
///
/// <para>
/// <b>Determinism is the only contract</b>: same <paramref name="jobId"/> +
/// same <paramref name="planId"/> ⇒ byte-identical Guid, forever, across
/// processes and restarts. Different inputs ⇒ different Guids with
/// vanishingly low collision probability (RFC 4122 Version-5 SHA-1).
/// </para>
///
/// <para>
/// Pure function — no clock, no random, no IO. Honours §I-2 / §I-4.
/// </para>
/// </summary>
public interface INarrativePlanIdMint
{
    /// <summary>
    /// Compute the deterministic NarrativePlanId for a given job + plan pair.
    /// </summary>
    /// <param name="jobId">Job correlation Guid. <see cref="Guid.Empty"/> is allowed
    /// (ad-hoc / out-of-job invocations) and is treated as a real value, not as missing data.</param>
    /// <param name="planId">Durable plan identifier (<see cref="SharedLibrary.Narrative.Conducting.NarrativePlan.Id"/>).
    /// Must be non-null and non-empty after trim.</param>
    /// <returns>A deterministic, non-empty Guid.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="planId"/> is null, empty, or whitespace.</exception>
    Guid Mint(Guid jobId, string planId);
}

using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Script;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — Orchestrator-side adapter for
/// NarrativeService's audience-trace publisher endpoint.
///
/// <para>
/// Mirrors <see cref="INarrativeChokepointClient"/>. Routes the call to
/// <c>POST /api/audience-traces/publish</c> on NarrativeService, which in
/// turn invokes <c>LiveAudienceTracePublisher</c> and POSTs the resulting
/// batch to IntelligenceService (single-writer per ADR-0010).
/// </para>
/// <para>
/// Wired but not yet inserted into the stage machine — like
/// <see cref="INarrativeChokepointClient"/> at Commit 7c. The orchestrator
/// will flip the switch in a focused follow-up so this commit ships only
/// the client + its contract.
/// </para>
/// </summary>
public interface IAudienceTracePublishClient
{
    /// <summary>
    /// POST <c>/api/audience-traces/publish</c> on NarrativeService.
    /// Throws <see cref="System.Net.Http.HttpRequestException"/> on non-2xx,
    /// <see cref="InvalidOperationException"/> if the response envelope is
    /// missing or unsuccessful.
    /// </summary>
    /// <returns>Number of trace rows written into IntelligenceService.</returns>
    Task<int> PublishAsync(
        NarrativePlan plan,
        Guid narrativePlanId,
        Guid jobId,
        CancellationToken ct = default);
}

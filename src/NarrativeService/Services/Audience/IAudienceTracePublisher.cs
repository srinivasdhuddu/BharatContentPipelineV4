using System;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Narrative.Graph;

namespace NarrativeService.Services.Audience;

/// <summary>
/// BNOS Phase I §H-4 follow-up — wires <see cref="AudienceTraceCollector"/>
/// into NarrativeService's live render path.
///
/// <para>
/// One-shot publisher: given a locked <see cref="NarrativeGraph"/> and the
/// surrounding plan + job identifiers, runs the VM, replays the audience
/// simulator, projects each step to an <see cref="AudienceTraceItem"/>,
/// and POSTs the batch through <see cref="IAudienceTraceWriter"/>
/// (single-writer per ADR-0010).
/// </para>
/// <para>Implementations MUST be deterministic for the same input
/// graph/planId/jobId.</para>
/// </summary>
public interface IAudienceTracePublisher
{
    /// <summary>Publish audience traces for the supplied graph + plan/job. Returns rows written.</summary>
    Task<int> PublishAsync(
        NarrativeGraph graph,
        Guid narrativePlanId,
        Guid jobId,
        CancellationToken ct = default);
}


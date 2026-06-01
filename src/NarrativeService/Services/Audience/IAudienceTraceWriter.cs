using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NarrativeService.Services.Audience;

/// <summary>
/// BNOS Phase I §H-4 — writes a batch of <see cref="AudienceTraceItem"/>
/// rows to IntelligenceService over the existing
/// <c>/api/intel/audience-traces/batch</c> single-writer endpoint
/// (ADR-0010).
///
/// <para>
/// NarrativeService's read-side audience trajectory is computed as part
/// of validation (pure, in <see cref="SharedLibrary.Narrative.Vm.AudienceTrajectory"/>);
/// this writer is the deferred persistence path so the data flywheel can
/// start collecting real traces without triggering any ML training today
/// (per §2 — deterministic-first, ML later).
/// </para>
/// </summary>
public interface IAudienceTraceWriter
{
    /// <summary>
    /// POSTs <paramref name="items"/> as a single batch. Returns the number
    /// of rows accepted by IntelligenceService. An empty list is a no-op
    /// that returns <c>0</c>.
    /// </summary>
    Task<int> AppendBatchAsync(IReadOnlyList<AudienceTraceItem> items, CancellationToken ct = default);
}

using System;
using System.Threading;
using System.Threading.Tasks;

namespace NarrativeService.Services.SelfCorrection;

/// <summary>
/// BNOS Commit 8c — single-writer audit-trail entry for an applied mutation.
/// Carries exactly the fields persisted to <c>intel.NarrativeMutations</c>.
/// </summary>
public sealed record NarrativeMutationAudit(
    Guid NarrativePlanId,
    string TriggeringValidatorLabel,
    string Strategy,
    int IterationNumber,
    string? DiagnosticMessage);

/// <summary>
/// BNOS Commit 8c — writes a mutation audit row to IntelligenceService's HTTP
/// surface (single-writer per ADR-0010). NarrativeService never touches the
/// <c>intel.*</c> schema directly.
/// </summary>
public interface INarrativeMutationWriter
{
    Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default);
}

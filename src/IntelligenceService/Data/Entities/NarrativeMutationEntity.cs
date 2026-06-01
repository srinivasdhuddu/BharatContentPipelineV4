using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.NarrativeMutations</c>. STUB schema for Commit 2.
/// Full self-correction-loop semantics ship in Commit 8 (per master spec §G).
/// We persist the placeholder columns now so Commit 8 only adds rows, never schema.
/// </summary>
public class NarrativeMutationEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }

    /// <summary>The validator that triggered the mutation (e.g. "tension-collapse").</summary>
    public string TriggeringValidatorLabel { get; set; } = string.Empty;

    /// <summary>Mutation strategy applied (e.g. "InjectConflictNode"). Filled in Commit 8.</summary>
    public string Strategy { get; set; } = string.Empty;

    public int IterationNumber { get; set; }
    public string? DiagnosticMessage { get; set; }

    public DateTime CreatedAt { get; set; }
}

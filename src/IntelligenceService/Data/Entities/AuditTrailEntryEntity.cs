using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.AuditTrailEntries</c>. Every mutating operation against IntelligenceService
/// (NarrativePlan upsert, mutation applied, identity locked) writes one row here.
/// Single-writer per ADR-0010; provenance per ADR-0011 §Audit.
/// </summary>
public class AuditTrailEntryEntity
{
    public Guid Id { get; set; }

    /// <summary>Operation tag (e.g. "narrative-plan.upsert", "mutation.applied").</summary>
    public string Operation { get; set; } = string.Empty;

    /// <summary>Optional reference to the affected aggregate (NarrativePlan id, etc.).</summary>
    public Guid? AggregateId { get; set; }

    /// <summary>Caller principal — "system" by default; flows from CorrelationContext.</summary>
    public string Actor { get; set; } = "system";

    /// <summary>JSON payload describing the change. Free-form by design.</summary>
    public string PayloadJson { get; set; } = "{}";

    /// <summary>Correlation id from <c>SharedLibrary.Diagnostics.Correlation</c> if available.</summary>
    public string? CorrelationId { get; set; }

    public DateTime CreatedAt { get; set; }
}

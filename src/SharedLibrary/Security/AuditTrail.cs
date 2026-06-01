namespace SharedLibrary.Security;

/// <summary>
/// SEC.6 — Canonical audit-trail entity.  Every editorial mutation in the
/// pipeline (Lab edits, fix actions, manual upload confirms, role changes)
/// writes one row.  Append-only; never updated nor deleted (DB enforces via
/// trigger added in DEPLOY).  Lives in the <c>provenance</c> schema per
/// ADR-0010 (one schema per service).
/// </summary>
public sealed class AuditTrailEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime OccurredAtUtc { get; init; } = DateTime.UtcNow;

    /// <summary>Logical user id (subject claim from the JWT).</summary>
    public required string User { get; init; }
    public required string Role { get; init; }
    public required string Action { get; init; }       // e.g. "lab.scene.edit"

    /// <summary>Logical entity touched, e.g. <c>Job/{id}/Scene/4</c>.</summary>
    public required string EntityRef { get; init; }

    /// <summary>JSON snapshot before the change (null for creates).</summary>
    public string? BeforeJson { get; init; }

    /// <summary>JSON snapshot after the change (null for deletes).</summary>
    public string? AfterJson { get; init; }

    public string? CorrelationId { get; init; }
    public string? UserAgent { get; init; }
    public string? RemoteAddr { get; init; }
}

public interface IAuditTrail
{
    Task RecordAsync(AuditTrailEntry entry, CancellationToken ct = default);
    Task<IReadOnlyList<AuditTrailEntry>> QueryAsync(string entityRef, int take = 100, CancellationToken ct = default);
}

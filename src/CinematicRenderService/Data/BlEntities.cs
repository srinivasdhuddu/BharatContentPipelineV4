// BL.10 — EF entities for durable Blender-job audit (schema `bl`).
// One table only: `BlenderJobs` keyed by (JobId, SceneNumber?).  Carries the
// full BlenderJobSpec as JSON so the recovery hosted service can re-publish
// the canonical command without re-deriving it.  Times stored UTC.
//
// Status discriminator (string for cheap migration / dashboard SQL):
//   "Pending"   — submitted, not yet completed/failed.  Recovery target.
//   "Completed" — terminal, OutputMp4Path set.
//   "Failed"    — terminal, FailureReason/Category/Retryable set.

using System.ComponentModel.DataAnnotations;

namespace CinematicRenderService.Data;

/// <summary>
/// One row per Blender job submission.  Compound key (JobId, SceneNumber?)
/// mirrors <c>BlenderJobCompletionRegistry.CompletionKey</c> exactly so a
/// row maps 1:1 to its in-memory TCS.
/// </summary>
public sealed class BlenderJobRow
{
    /// <summary>Synthetic surrogate key — keeps EF happy with nullable SceneNumber in compound PK.</summary>
    [Key]
    public Guid RowId { get; set; }

    public Guid JobId { get; set; }
    public int? SceneNumber { get; set; }

    [Required, MaxLength(16)]
    public string Status { get; set; } = "Pending";   // Pending | Completed | Failed

    /// <summary>JSON-serialised <see cref="SharedLibrary.RenderEngines.Blender.BlenderJobSpec"/>.</summary>
    [Required]
    public string SpecJson { get; set; } = string.Empty;

    // Completed-only.
    [MaxLength(1024)]
    public string? OutputMp4Path { get; set; }

    public TimeSpan? ActualDuration { get; set; }
    public decimal? ActualCostUsd { get; set; }

    // Failed-only.
    [MaxLength(1024)]
    public string? FailureReason { get; set; }

    [MaxLength(64)]
    public string? FailureCategory { get; set; }

    public bool? Retryable { get; set; }

    // Audit.
    public DateTime EnqueuedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

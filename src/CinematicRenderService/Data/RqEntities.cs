// RQ.8 — EF entities for the durable render queue (schema `rq`).
// Three tables — RenderJobs (idempotency by Key) / RenderJobOutcomes (append-only audit) /
// RenderBatchOutbox (durable Fired flag for exactly-once RenderReadyEvent across pod restarts).
// All times stored UTC. Enums persisted as int for cheap migrations.
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CinematicRenderService.Data;

/// <summary>One row per RenderJob. Unique by `Key` (= "{JobId}:{Language}:{Scene:000}").</summary>
public sealed class RenderJobRow
{
    [Key]
    public Guid RenderJobId { get; set; }

    [Required, MaxLength(160)]
    public string Key { get; set; } = string.Empty;

    public Guid JobId { get; set; }
    public Guid BatchId { get; set; }

    [Required, MaxLength(32)]
    public string Language { get; set; } = string.Empty;

    public int SceneNumber { get; set; }

    /// <summary>Cast of <see cref="SharedLibrary.Contracts.Render.V1.RenderMode"/>.</summary>
    public int Mode { get; set; }

    [Required, MaxLength(512)]
    public string SceneWorkspacePath { get; set; } = string.Empty;

    [Required, MaxLength(512)]
    public string OutputDirectory { get; set; } = string.Empty;

    public int AttemptNumber { get; set; }
    public DateTime EnqueuedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>One row per recorded outcome. Multiple per RenderJobId on retry — append-only.</summary>
public sealed class RenderJobOutcomeRow
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }

    public Guid RenderJobId { get; set; }
    public Guid JobId { get; set; }
    public Guid BatchId { get; set; }

    [Required, MaxLength(160)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Cast of <see cref="SharedLibrary.Contracts.Render.V1.RenderJobStatus"/>.</summary>
    public int Status { get; set; }

    [MaxLength(1024)]
    public string? OutputPath { get; set; }

    [MaxLength(1024)]
    public string? ErrorReason { get; set; }

    public int AttemptNumber { get; set; }
    public int DurationMs { get; set; }
    public DateTime ResolvedAtUtc { get; set; }
}

/// <summary>One row per RenderBatch. Durable Fired flag → exactly-once RenderReadyEvent.</summary>
public sealed class RenderBatchOutboxRow
{
    [Key]
    public Guid BatchId { get; set; }

    public Guid JobId { get; set; }
    public int TotalJobs { get; set; }
    public int TotalScenes { get; set; }

    /// <summary>Comma-separated language list (positional record on the wire — flattened for storage).</summary>
    [Required, MaxLength(512)]
    public string LanguagesCsv { get; set; } = string.Empty;

    public DateTime StartedAtUtc { get; set; }

    /// <summary>0 = not fired, 1 = fired. Atomic UPDATE WHERE Fired=0 → exactly-once latch.</summary>
    public bool Fired { get; set; }

    public DateTime? FiredAtUtc { get; set; }
}

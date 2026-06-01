using System;

namespace IntelligenceService.Data.Entities;

/// <summary>BNOS — <c>intel.Shots</c>. One row per compiled shot (Layer 6 output).</summary>
public class ShotEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }
    public Guid BeatId { get; set; }
    public string ShotKey { get; set; } = string.Empty;
    public int OrderInBeat { get; set; }

    public int Type { get; set; }            // ShotType enum
    public int DurationSeconds { get; set; }
    public int CameraMove { get; set; }      // CameraMove enum
    public int LensMm { get; set; }
    public string? Notes { get; set; }
    public string StyleProfileName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}

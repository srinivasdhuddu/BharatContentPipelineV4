using System;

namespace IntelligenceService.Data.Entities;

/// <summary>BNOS — <c>intel.NarrativeNodes</c>. One row per ENG node within a plan.</summary>
public class NarrativeNodeEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }

    /// <summary>Stable string id used by the runtime (e.g. "scene_3_storm").</summary>
    public string NodeKey { get; set; } = string.Empty;

    public int NodeType { get; set; }
    public int Phase { get; set; }
    public int DurationSeconds { get; set; }
    public string Emotion { get; set; } = string.Empty;
    public string CharactersCsv { get; set; } = string.Empty;
    public string? PayloadJson { get; set; }

    public DateTime CreatedAt { get; set; }
}

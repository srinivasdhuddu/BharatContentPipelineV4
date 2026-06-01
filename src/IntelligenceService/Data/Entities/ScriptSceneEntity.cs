using System;

namespace IntelligenceService.Data.Entities;

/// <summary>BNOS — <c>intel.ScriptScenes</c>. One row per locked scene.</summary>
public class ScriptSceneEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }

    /// <summary>Stable scene id (e.g. "scene_3_storm"). Unique within the plan.</summary>
    public string SceneKey { get; set; } = string.Empty;

    public int OrderInPlan { get; set; }
    public string Title { get; set; } = string.Empty;
    public int DurationSeconds { get; set; }
    public int Phase { get; set; }
    public string Emotion { get; set; } = string.Empty;
    public string CharactersCsv { get; set; } = string.Empty;

    /// <summary>FK back to <see cref="NarrativeNodeEntity.NodeKey"/> within the same plan.</summary>
    public string? NarrativeNodeKey { get; set; }

    public DateTime CreatedAt { get; set; }
}

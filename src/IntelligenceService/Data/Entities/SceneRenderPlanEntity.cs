using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.SceneRenderPlans</c>. The renderable blueprint for one scene,
/// produced by NarrativeService and consumed by CinematicRenderService.
/// </summary>
public class SceneRenderPlanEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }
    public string SceneKey { get; set; } = string.Empty;
    public string RenderEngine { get; set; } = string.Empty; // "blender", "ue5", "comfyui"
    public string BlueprintJson { get; set; } = "{}";
    public int PriorityTier { get; set; }
    public DateTime CreatedAt { get; set; }
}

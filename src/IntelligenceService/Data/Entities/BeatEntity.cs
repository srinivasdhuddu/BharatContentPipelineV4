using System;

namespace IntelligenceService.Data.Entities;

/// <summary>BNOS — <c>intel.Beats</c>. Atomic narrative unit. One row per <c>Beat</c>.</summary>
public class BeatEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }
    public Guid ScriptSceneId { get; set; }

    public string BeatKey { get; set; } = string.Empty;
    public int OrderInScene { get; set; }

    public int Kind { get; set; }
    public int DurationSeconds { get; set; }
    public string Emotion { get; set; } = string.Empty;
    public string CharactersCsv { get; set; } = string.Empty;

    public string? DialogueText { get; set; }
    public string? ActionDescription { get; set; }
    public string? VisualDescription { get; set; }

    public string? NarrativeNodeKey { get; set; }
    public DateTime CreatedAt { get; set; }
}

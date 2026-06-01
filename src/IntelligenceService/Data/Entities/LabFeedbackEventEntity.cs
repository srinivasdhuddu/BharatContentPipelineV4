using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.LabFeedbackEvents</c>. ValidationService writes one row per
/// scorer per artifact (Commit 8 closes the loop on these). Read by
/// NarrativeService to decide whether to mutate &amp; re-render.
/// </summary>
public class LabFeedbackEventEntity
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public string ScorerName { get; set; } = string.Empty; // "clip", "syncnet", ...
    public double Score { get; set; }
    public bool ThresholdMet { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; }
}

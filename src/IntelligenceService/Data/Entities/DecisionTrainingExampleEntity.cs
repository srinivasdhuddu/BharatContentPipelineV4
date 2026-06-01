using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.DecisionTrainingExamples</c>. Append-only log used as the
/// training set for the on-device decision predictor.
/// </summary>
public class DecisionTrainingExampleEntity
{
    public Guid Id { get; set; }
    public string FeatureJson { get; set; } = "{}";
    public string LabelJson { get; set; } = "{}";
    public string Source { get; set; } = string.Empty; // "human", "scorer", "manual"
    public DateTime CreatedAt { get; set; }
}

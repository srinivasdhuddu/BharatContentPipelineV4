using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.DecisionPredictions</c>. Cache of model decisions keyed by
/// a stable feature hash so identical inputs return identical decisions in O(1).
/// </summary>
public class DecisionPredictionEntity
{
    public Guid Id { get; set; }
    public string FeatureHash { get; set; } = string.Empty;
    public string Prediction { get; set; } = string.Empty;
    public double ConfidencePct { get; set; }
    public DateTime CreatedAt { get; set; }
}

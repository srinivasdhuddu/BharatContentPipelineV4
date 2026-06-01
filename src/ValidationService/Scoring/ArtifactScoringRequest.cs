using System;

namespace ValidationService.Scoring;

/// <summary>BNOS — input to a single artifact scorer.</summary>
public sealed record ArtifactScoringRequest(
    Guid JobId,
    Guid? NarrativePlanId,
    string ArtifactKey,
    string ArtifactPath,
    string? ReferencePath = null,
    string? PromptText = null,
    string? MetadataJson = null);

/// <summary>BNOS — output of a single scorer for a single artifact.</summary>
public sealed record ArtifactScore(
    string ScorerName,
    string ArtifactKey,
    double Score,
    bool ThresholdMet,
    string DiagnosticsJson);

/// <summary>BNOS — bundle returned by <see cref="IValidationOrchestrator.ScoreAsync"/>.</summary>
public sealed record ValidationReport(
    Guid JobId,
    Guid? NarrativePlanId,
    string ArtifactKey,
    System.Collections.Generic.IReadOnlyList<ArtifactScore> Scores,
    bool AllThresholdsMet);

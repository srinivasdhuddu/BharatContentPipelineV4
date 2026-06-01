using System;

namespace IntelligenceService.Data.Entities;

/// <summary>
/// BNOS — <c>intel.MeasuredArtifactScores</c> (BNOS03 / Commit 8b).
/// </summary>
/// <remarks>
/// <para>
/// Objective post-render measurement (the "critic's ask" per master-spec §C).
/// One row per (artifact, scorer) pair. Owned exclusively by IntelligenceService
/// per ADR-0010; written by ValidationService via the IntelligenceService HTTP
/// surface, never directly via DB.
/// </para>
/// <para>
/// Distinct from <c>intel.LabFeedbackEvents</c>: that table records subjective
/// human ratings; this one records objective ML-scorer outputs (CLIP, InsightFace,
/// SyncNet, BRISQUE, aesthetic, perceptual-hash). The mutation loop reads from
/// here when deciding whether to retry (Commit 8c).
/// </para>
/// </remarks>
public class MeasuredArtifactScoreEntity
{
    public Guid Id { get; set; }

    /// <summary>The job whose render produced this artifact (may be Guid.Empty for ad-hoc scoring).</summary>
    public Guid JobId { get; set; }

    /// <summary>The plan the artifact belongs to (nullable for non-narrative tests).</summary>
    public Guid? NarrativePlanId { get; set; }

    /// <summary>Stable identifier for the artifact under test (scene key, shot key, asset key, etc.).</summary>
    public string ArtifactKey { get; set; } = string.Empty;

    /// <summary>Logical scorer name — one of the locked 6 in §C: clip, insightface, syncnet, brisque, aesthetic, phash.</summary>
    public string ScorerName { get; set; } = string.Empty;

    /// <summary>Score in [0, 1]. Higher = better.</summary>
    public double Score { get; set; }

    /// <summary>True if the score met or exceeded the scorer's locked threshold.</summary>
    public bool ThresholdMet { get; set; }

    /// <summary>JSON blob of per-scorer diagnostics (e.g. failure mode hints, model version).</summary>
    public string DiagnosticsJson { get; set; } = "{}";

    public DateTime MeasuredAt { get; set; }
}

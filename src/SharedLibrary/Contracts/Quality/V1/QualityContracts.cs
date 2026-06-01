// QG.0 — Quality Gate contracts (V1).
// Sister of FeedbackContracts (FB.0). Closes COS-critique Gap #4: until now nothing in the
// platform refused bad output — operator was the only quality bar. QG consumes the FB
// substrate (FB.0) plus auto-judges (loudness, story-coherence, asset-reuse) and returns
// a single verdict the orchestrator/render pipeline can act on.
//
// Lifecycle (one decision-point: pre-publish, pre-render, pre-asset-promote):
//   Caller assembles QualityGateRequest(JobId, TargetType, TargetKey, Signals)
//     → IQualityGate.EvaluateAsync(request)
//     → each registered IQualityJudge runs, produces a QualityCheckResult per dimension
//     → CompositeQualityGate aggregates: worst verdict wins (Block > Warn > Pass)
//     → if final verdict == Block → QualityGateBlockedEvent emitted on `feedback` exchange
//     → caller branches: Pass → continue, Warn → continue + log, Block → reject + retry
//
// Verdicts are *advisory contracts*: this layer only judges. Enforcement (HTTP 409, retry
// policy, dead-letter) is the orchestrator's call. Judges are pure functions of (target +
// signals + read-only feedback aggregate).
using System;
using System.Collections.Generic;

namespace SharedLibrary.Contracts.Quality.V1;

/// <summary>What axis is being judged. Loose extensibility via <see cref="QualityDimensions"/>.</summary>
public static class QualityDimensions
{
    /// <summary>Operator accept-rate for this target (read from FB aggregator).</summary>
    public const string AcceptRate     = "accept_rate";
    /// <summary>Audio loudness in LUFS — judged against -23 ± 2 broadcast standard.</summary>
    public const string AudioLoudness  = "audio_loudness";
    /// <summary>Asset reuse signal — too many rejects in window means asset is degenerate.</summary>
    public const string AssetReuse     = "asset_reuse";
    /// <summary>Story-coherence score (0..1) — judged against minimum threshold.</summary>
    public const string StoryCoherence = "story_coherence";
    /// <summary>Render duration vs SLA budget (RM milestone).</summary>
    public const string RenderDuration = "render_duration";
}

/// <summary>Verdict from a single judge or the composite gate. Worst-wins under aggregation.</summary>
public enum QualityVerdict
{
    /// <summary>Inside spec. Caller should proceed.</summary>
    Pass = 0,
    /// <summary>Borderline. Caller should proceed but log + flag for review.</summary>
    Warn = 1,
    /// <summary>Out of spec. Caller MUST reject the artefact and retry/regenerate.</summary>
    Block = 2
}

/// <summary>
/// Numeric + categorical signals fed to judges. Open-ended dictionary so new judges can
/// be added without recompiling SharedLibrary callers. Convention: keys lowercase_snake.
/// Common keys: "loudness_lufs", "story_coherence_score", "render_duration_seconds".
/// </summary>
public sealed record QualitySignals(IReadOnlyDictionary<string, double> Numeric)
{
    public static QualitySignals Empty { get; } = new(new Dictionary<string, double>(0));

    public double? TryGet(string key) =>
        Numeric.TryGetValue(key, out var v) ? v : null;
}

/// <summary>
/// Input to <see cref="IQualityGate.EvaluateAsync"/>. <c>TargetType</c>/<c>TargetKey</c> are
/// the same shape used by FB.0 (FeedbackEvent) — judges that consult feedback aggregates
/// look the target up directly.
/// </summary>
public sealed record QualityGateRequest(
    Guid JobId,
    string TargetType,
    string TargetKey,
    QualitySignals Signals);

/// <summary>One judge's verdict on one dimension. Immutable.</summary>
public sealed record QualityCheckResult(
    string Dimension,
    QualityVerdict Verdict,
    /// <summary>Numeric score the judge produced (0..1 for fractions; raw for LUFS etc.). Null if N/A.</summary>
    double? Score,
    /// <summary>Human-readable explanation — surfaced in operator UI + logs.</summary>
    string Reason);

/// <summary>Aggregate outcome of the gate. <see cref="OverallVerdict"/> = worst of all checks.</summary>
public sealed record QualityGateOutcome(
    Guid JobId,
    string TargetType,
    string TargetKey,
    QualityVerdict OverallVerdict,
    IReadOnlyList<QualityCheckResult> Checks,
    DateTime EvaluatedAtUtc)
{
    /// <summary>Convenience: did this artefact pass?</summary>
    public bool IsPass => OverallVerdict == QualityVerdict.Pass;
    /// <summary>Convenience: must this artefact be rejected?</summary>
    public bool IsBlocked => OverallVerdict == QualityVerdict.Block;
}

// ---- Bus events (MessageCatalog reservation: feedback.* exchange — QG rides FB's exchange) ----

/// <summary>
/// Emitted when the gate returns Block. Producer: any service running the gate
/// (Orchestrator, CinematicRenderService, AssetIntelligenceService). Consumers: Orchestrator
/// (transitions job state), MLN.x training (negative labels), operator dashboard.
/// </summary>
public sealed record QualityGateBlockedEvent(
    Guid JobId,
    string TargetType,
    string TargetKey,
    IReadOnlyList<string> FailedDimensions,
    string ReasonSummary,
    DateTime BlockedAtUtc);

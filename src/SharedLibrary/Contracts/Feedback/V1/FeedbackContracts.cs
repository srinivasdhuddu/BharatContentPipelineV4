// FB.0 — Feedback Loop contracts (V1).
// Sister of RenderQueueContracts (RQ.0). Closes COS-critique Gap #3: nothing in the system
// learns from operator decisions. Every accept/reject/edit/quality-score flowing out of the
// Lab UI (or auto-judges) is captured as an immutable FeedbackEvent, aggregated into a
// rolling stat window per target, and emitted on the bus for ML.NET consumption (MLN.x).
//
// Lifecycle (one decision → one event):
//   Operator clicks Accept/Reject (or auto-judge fires)
//     → IFeedbackEngine.RecordAsync(FeedbackEvent)
//     → IFeedbackStore appends (idempotent on EventId)
//     → IFeedbackAggregator updates rolling window for (TargetType, TargetKey)
//     → LabFeedbackEmittedEvent published on the `feedback` exchange
//     → MLN.x training jobs consume the event stream as labelled rows
//
// All records are immutable + JSON-friendly (positional records, no DateTime defaults).
using System;

namespace SharedLibrary.Contracts.Feedback.V1;

/// <summary>The kind of operator/auto-judge decision being captured.</summary>
public enum FeedbackKind
{
    /// <summary>Operator approved the asset/render output as-is.</summary>
    AssetAccepted = 0,
    /// <summary>Operator rejected the asset/render output (regenerate / replace).</summary>
    AssetRejected = 1,
    /// <summary>Operator approved a render batch for downstream compose.</summary>
    RenderApproved = 2,
    /// <summary>Operator rejected a render batch (back to RQ with new mode/params).</summary>
    RenderRejected = 3,
    /// <summary>Operator edited the timeline IR in Video Lab (segment hash diff captured).</summary>
    UserEdit = 4,
    /// <summary>Quality score (0..1) emitted by an auto-judge — story coherence, audio loudness, etc.</summary>
    QualityScore = 5
}

/// <summary>
/// What the feedback is *about*. Used as the rolling-window aggregation key together with
/// <see cref="FeedbackEvent.TargetKey"/>. Loose strings (not an enum) so MLN.x can introduce
/// new heads without a SharedLibrary recompile.
/// </summary>
public static class FeedbackTargetTypes
{
    public const string Asset       = "asset";
    public const string RenderBatch = "render_batch";
    public const string Scene       = "scene";
    public const string Voice       = "voice";
    public const string Timeline    = "timeline";
}

/// <summary>
/// One immutable operator/auto-judge decision. Idempotency key = <see cref="EventId"/>;
/// duplicate writes with the same EventId are swallowed by the store.
/// </summary>
public sealed record FeedbackEvent(
    Guid EventId,
    Guid JobId,
    string TargetType,
    /// <summary>Stable identity for the thing being judged. e.g. AssetItem.Key, RenderJob.Key, "scene:003".</summary>
    string TargetKey,
    FeedbackKind Kind,
    /// <summary>Optional 0..1 score (only meaningful for <see cref="FeedbackKind.QualityScore"/>).</summary>
    double? Score,
    /// <summary>Free-form operator note (UI rejection reason, judge dimension, etc.).</summary>
    string? Reason,
    /// <summary>Operator id or "auto:{judgeName}".</summary>
    string Actor,
    DateTime CreatedAtUtc);

/// <summary>
/// Rolling-window aggregate per (TargetType, TargetKey). Recomputed on every event; small
/// enough that we can keep the last N events in memory cold-start. MLN.x consumes the event
/// stream directly — this aggregate is for back-pressure UI + cold heuristic decisions.
/// </summary>
public sealed record FeedbackAggregate(
    string TargetType,
    string TargetKey,
    int TotalEvents,
    int Accepts,
    int Rejects,
    int Edits,
    /// <summary>Mean of all <see cref="FeedbackKind.QualityScore"/> events in the window. Null if none.</summary>
    double? MeanQualityScore,
    /// <summary>Accepts / (Accepts + Rejects). Null if no accept/reject events.</summary>
    double? AcceptRate,
    DateTime LastUpdatedUtc);

// ---- Bus events (MessageCatalog reservation: feedback.* exchange) ----

/// <summary>
/// Fan-out event emitted on every recorded FeedbackEvent. Producer: any Lab service or
/// auto-judge. Consumers: ML.NET training jobs (MLN.x), Orchestrator (for cost/quality
/// dashboards), and the Quality Gate (QG.x — closes Gap #4).
/// </summary>
public sealed record LabFeedbackEmittedEvent(
    Guid EventId,
    Guid JobId,
    string TargetType,
    string TargetKey,
    FeedbackKind Kind,
    double? Score,
    string Actor,
    DateTime EmittedAtUtc);

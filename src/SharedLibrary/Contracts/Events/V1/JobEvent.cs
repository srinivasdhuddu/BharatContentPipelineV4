namespace SharedLibrary.Events;

/// <summary>
/// Append-only domain event for the V3.1 event-sourced orchestrator.
/// Every meaningful state transition on a <c>PipelineJob</c> produces a JobEvent.
/// The reducer over a job's event log determines the next action to schedule.
/// </summary>
/// <param name="JobId">The pipeline job the event belongs to.</param>
/// <param name="Sequence">
/// 1-based per-job monotonic sequence. The store assigns this on append;
/// (JobId, Sequence) is unique.
/// </param>
/// <param name="Type">
/// Well-known event type. See <see cref="JobEventTypes"/> for the canonical vocabulary.
/// </param>
/// <param name="At">UTC timestamp the event was appended.</param>
/// <param name="PayloadJson">Opaque JSON payload (may be empty).</param>
/// <param name="WorldStateVersion">
/// Optional pointer to the WorldState version produced by this event, enabling
/// reducers to resolve the canonical artifact without re-reading the whole log.
/// </param>
public sealed record JobEvent(
    Guid JobId,
    long Sequence,
    string Type,
    DateTime At,
    string PayloadJson,
    int? WorldStateVersion = null);

/// <summary>
/// Canonical event type vocabulary. Keep this list curated — adding a type here
/// is the gate for wiring a new reducer branch.
/// </summary>
public static class JobEventTypes
{
    // ── Lifecycle ──────────────────────────────────────────────
    public const string JobCreated          = "JobCreated";

    // ── Legacy (slideshow) pipeline ────────────────────────────
    public const string ScriptReady         = "ScriptReady";
    public const string TranslationReady    = "TranslationReady";
    public const string VoiceReady          = "VoiceReady";
    public const string VideoReady          = "VideoReady";    // Shotstack slideshow output
    public const string ReviewApproved      = "ReviewApproved";
    public const string Uploaded            = "Uploaded";

    // ── V3.1 cinematic pipeline ────────────────────────────────
    public const string ReasoningReady      = "ReasoningReady";
    public const string ContinuityReady     = "ContinuityReady";
    public const string StyleLocked         = "StyleLocked";
    public const string PlanBuilt           = "PlanBuilt";
    public const string PlanLocked          = "PlanLocked";
    public const string PlanRejected        = "PlanRejected";
    public const string AssetsReady         = "AssetsReady";
    public const string AssetRegenerationRequested = "AssetRegenerationRequested";
    public const string TimelineCompiled    = "TimelineCompiled";
    public const string TimelineEdited      = "TimelineEdited";
    public const string RenderStarted       = "RenderStarted";
    public const string RenderCompleted     = "RenderCompleted";
    public const string RenderFailed        = "RenderFailed";
    public const string DirectorEdit        = "DirectorEdit";
    public const string StyleChanged        = "StyleChanged";
}

using SharedLibrary.Enums;

namespace SharedLibrary.Models.World;

// ─────────────────────────────────────────────────────────────────────────────
// WorldState — the single canonical, immutable, content-hashed artifact
// produced and consumed by every V3.1 service.
//
// Layers are appended, never mutated. Each new layer produces version+1.
// Null-layer fields mean "not yet computed" (useful for Slideshow short-circuit).
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Root WorldState document. One file per (jobId, version).</summary>
public sealed record WorldState(
    Guid JobId,
    int Version,
    int? ParentVersion,
    string ContentHash,                 // SHA256 of canonical JSON, excluding ContentHash itself
    DateTime CreatedAt,
    RenderMode RenderModes,

    ScriptLayer?     Script     = null,
    ReasoningLayer?  Reasoning  = null,
    ContinuityLayer? Continuity = null,
    StyleProfile?    Style      = null,
    PlanLayer?       Plan       = null,
    AssetsLayer?     Assets     = null,
    TimelineLayer?   Timeline   = null,
    RenderIR?        RenderIR   = null,

    IReadOnlyList<ProvenanceEntry>? Provenance = null
);

// ─── Script layer ────────────────────────────────────────────────────────────
public sealed record ScriptLayer(
    IReadOnlyList<Scene> Scenes,
    IReadOnlyList<Beat> Beats,
    IReadOnlyList<EmotionArcPoint> EmotionArc,
    IReadOnlyList<PhonemeFrame>? Phonemes = null);

public sealed record Scene(string Id, int Index, string Text, double StartSec, double DurationSec);
public sealed record Beat(string SceneId, double AtSec, string Label);
public sealed record EmotionArcPoint(double AtSec, EmotionTag Emotion, double Intensity);

/// <summary>
/// Phoneme timing row emitted by VoiceService. Slice 8 consumes these to drive
/// the 6-viseme lip-sync lane on the character track.
/// </summary>
public sealed record PhonemeFrame(
    string SceneId,
    string EntityId,
    double AtSec,
    double DurationSec,
    string Phoneme);

// ─── Reasoning layer ─────────────────────────────────────────────────────────
public sealed record ReasoningLayer(
    IReadOnlyDictionary<string /*sceneId*/, SceneReasoning> PerScene);

public sealed record SceneReasoning(
    IReadOnlyList<Entity> Entities,
    IReadOnlyList<VerbEvent> Verbs,
    string Environment,
    string Terrain,
    WeatherState Weather,
    TimeOfDay TimeOfDay,
    EmotionTag DominantEmotion,
    MovementIntensity Movement,
    bool RequiresInteraction,
    bool RequiresPhysics);

public sealed record Entity(string Id, string Category, string Name, string? Nativity = null);
public sealed record VerbEvent(string EntityId, string Verb, double StartSec, double DurationSec, string? EasingHint = null);

// ─── Continuity layer ────────────────────────────────────────────────────────
public sealed record ContinuityLayer(IReadOnlyList<SceneContinuityEdge> Edges);

public sealed record SceneContinuityEdge(
    string FromSceneId,
    string ToSceneId,
    IReadOnlyDictionary<string, string> CarriedState,   // e.g. { "ground":"wet", "lighting":"overcast" }
    IReadOnlyDictionary<string, string> CharacterState, // e.g. { "farmer-01":"fatigued" }
    double EmotionalDelta,
    TransitionHint Transition);

// ─── Style layer ─────────────────────────────────────────────────────────────
public sealed record StyleProfile(
    string Id,
    string ArtStyle,         // e.g. "cartoon_flat"
    string ColorPalette,     // e.g. "warm_earthy"
    string LineStyle,
    string TextureStyle,
    string PromptSuffix,
    string NegativePrompt,
    string ContentHash);

// ─── Plan layer ──────────────────────────────────────────────────────────────
public sealed record PlanLayer(
    IReadOnlyList<AssetPlanItem> Items,
    IReadOnlyList<DependencyEdge> DependencyGraph,
    IReadOnlyDictionary<string /*itemId*/, double> Ranking,
    decimal EstimatedCostUsd,
    PlanStatus Status,
    DateTime? LockedAt);

public enum PlanStatus { Draft = 0, Reviewing = 1, Locked = 2, Rejected = 3 }

public sealed record AssetPlanItem(
    string Id,
    string Category,
    string Name,
    string? Behavior,
    string? Nativity,
    IReadOnlyList<string> Tags,
    PlanItemState State,              // Reuse | Regenerate | Missing
    Guid? ResolvedAssetId,
    double? StyleMatch);

public enum PlanItemState { Reuse = 0, Regenerate = 1, Missing = 2 }

public sealed record DependencyEdge(string ParentKey, string ChildKey, string Rule);

// ─── Assets layer (after factory) ────────────────────────────────────────────
public sealed record AssetsLayer(IReadOnlyList<AssetResolution> Resolved);

public sealed record AssetResolution(
    string PlanItemId,
    Guid AssetId,
    string Path,
    string ContentHash,
    double StyleMatch,
    double NativityMatch);

// ─── Timeline layer ──────────────────────────────────────────────────────────
public sealed record TimelineLayer(
    IReadOnlyList<AnimationTrack> Tracks,
    IReadOnlyList<CameraKeyframe> Cameras,
    IReadOnlyList<FxLane> FxLanes,
    double TotalDurationMs);

public sealed record AnimationTrack(
    int Lane,                       // 0..10 as per spec §3.7
    Guid AssetId,
    string Action,                  // verb
    double StartMs,
    double DurationMs,
    string Easing,
    double ParallaxFactor,
    string Anchor,
    IReadOnlyList<Keyframe> Keyframes,
    IReadOnlyList<string> Triggers);

public sealed record Keyframe(double AtMs, IReadOnlyDictionary<string, double> Properties);
public sealed record CameraKeyframe(double AtMs, double PanX, double PanY, double Zoom, double Shake);
public sealed record FxLane(int Lane, string Kind, double StartMs, double DurationMs, double Intensity);

// ─── RenderIR layer (backend-agnostic) ───────────────────────────────────────
public sealed record RenderIR(
    string Version,                 // IR schema version, e.g. "1.0"
    IReadOnlyList<RenderInput> Inputs,
    IReadOnlyList<RenderLayer> Layers,
    IReadOnlyList<RenderFilter> Filters,
    RenderAudioGraph Audio,
    RenderOutput Output,
    // VL.1 — incremental-render segmentation. NULL on cold-start IRs that
    // pre-date VL.1; populated by the VideoLab compile path so VL.2's
    // IncrementalRenderer can dirty-check & re-encode only changed segments.
    // Each segment carries a deterministic SHA-256 over its slice of the IR
    // (inputs+layers+filters+audio refs touching its [StartMs, StartMs+DurationMs)
    // window). CachedMp4Path points at a previously-rendered segment MP4 when
    // SegmentCache hits; null when the segment must be re-rendered.
    IReadOnlyList<RenderSegment>? Segments = null);

public sealed record RenderInput(string Id, string Kind, string Path, string ContentHash);
public sealed record RenderLayer(int Order, string InputId, IReadOnlyDictionary<string, string> Params);
public sealed record RenderFilter(string Name, IReadOnlyDictionary<string, string> Params);
public sealed record RenderAudioGraph(IReadOnlyList<string> VoiceInputIds, IReadOnlyList<string> SfxInputIds, string? MusicInputId);
public sealed record RenderOutput(int WidthPx, int HeightPx, int Fps, string Codec, string Container);

/// <summary>
/// VL.1 — One contiguous timeline window in a <see cref="RenderIR"/>. Segments
/// are non-overlapping and ordered by <see cref="Index"/>. <see cref="ContentHash"/>
/// is a deterministic SHA-256 hex string covering everything in the IR that
/// touches the segment's window (inputs referenced by its layers, filter params,
/// audio refs, output codec/fps/dims). When <see cref="CachedMp4Path"/> is
/// non-null, VL.2's IncrementalRenderer copy-muxes that file instead of
/// re-encoding the segment.
/// </summary>
public sealed record RenderSegment(
    int Index,
    double StartMs,
    double DurationMs,
    string ContentHash,
    string? CachedMp4Path,
    IReadOnlyList<int> LayerOrders);

// ─── Provenance ──────────────────────────────────────────────────────────────
public sealed record ProvenanceEntry(
    string Layer,                   // e.g. "reasoning", "assets:farmer-01"
    string Engine,                  // "gpt-4o", "sdxl-1.0", "elevenlabs-v2" // LAW-6-FALLBACK-OK
    string? Model,
    string? Prompt,
    long? Seed,                     // deterministic seed vault
    decimal? CostUsd,
    DateTime At);

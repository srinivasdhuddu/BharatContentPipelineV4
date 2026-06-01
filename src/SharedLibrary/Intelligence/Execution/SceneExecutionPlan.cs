// STAGE.1 — Gap A: SceneExecutionPlan superset.
// Locks (Mode, Assets, Camera, Audio, Performance) per scene.  Single source
// of truth for the render path — Timeline + IRenderEngine consume this.

using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Execution;

/// <summary>
/// Per-scene execution plan.  Produced by <c>ICinematicConductor</c> from
/// INTEL inputs (SceneRenderPlan + AssetBundle + ML predictions + identity
/// locks + recent lab feedback).  Consumed by Timeline + IRenderEngine.
/// </summary>
public sealed record SceneExecutionPlan(
    int SceneNumber,
    RenderMode Mode,
    AssetBundle Assets,
    CameraPlan Camera,
    AudioPlan Audio,
    PerformancePlan Performance,
    /// <summary>Identity ids that must be locked when rendering this scene.</summary>
    IReadOnlyList<Guid> IdentityLocks,
    /// <summary>Predicted scene cost in USD (from ML head 3 + render mode rate).</summary>
    decimal ExpectedCostUsd,
    /// <summary>Predicted scene duration in seconds.</summary>
    float ExpectedDurationSeconds);

/// <summary>Assets a scene needs, partitioned by tier.</summary>
public sealed record AssetBundle(
    IReadOnlyList<string> CriticalAssetKeys,
    IReadOnlyList<string> SecondaryAssetKeys,
    IReadOnlyList<string> LowAssetKeys,
    /// <summary>Earliest second by which Critical assets must be ready (CPM result).</summary>
    float CriticalReadyBySeconds);

/// <summary>Camera intent for the scene.</summary>
public sealed record CameraPlan(
    string ShotType,           // "wide" | "medium" | "close" | "extreme-close"
    string Movement,           // "static" | "dolly-in" | "dolly-out" | "pan" | "tilt"
    int FocalLengthMm,         // 24 / 35 / 50 / 85
    float? DollyEndAtSecond);

/// <summary>Audio intent for the scene.</summary>
public sealed record AudioPlan(
    string VoiceLanguage,      // ISO-639-1 or BCP-47
    string VoiceCharacterId,   // matches CharacterIdentity.CharacterName
    string? BgmMoodToken,      // matches BgmMoodVocabularySeedData.Moods
    float BgmVolumeDb,         // negative number; -16 LUFS by default
    bool DuckOnDialogue);

/// <summary>Performance intent — gestures, emotion, gaze for this scene.</summary>
public sealed record PerformancePlan(
    EmotionArc Emotion,
    IReadOnlyList<GestureBeat> Gestures,
    GazeTarget Gaze);

/// <summary>Emotion arc across the scene: 0..1 intensities at start/peak/end.</summary>
public sealed record EmotionArc(
    string EmotionLabel,       // matches EmotionClassSeedData.Classes
    float StartIntensity,
    float PeakIntensity,
    float PeakAtSecond,
    float EndIntensity);

/// <summary>One gesture beat for one character.</summary>
public sealed record GestureBeat(
    Guid CharacterIdentityId,
    string GestureKey,         // "gentle-namaste" | "raise-bow" | etc.
    float AtSecond,
    float Intensity);

/// <summary>Where each character is looking.</summary>
public sealed record GazeTarget(
    IReadOnlyDictionary<Guid, string> CharacterToTarget,
    /// <summary>Target = other character id (Guid.ToString()) or prop key (e.g. "prop/<key>").</summary>
    float AtSecond);

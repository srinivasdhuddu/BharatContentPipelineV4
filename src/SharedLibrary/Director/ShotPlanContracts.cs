// Cinema OS Phase X — A.8 KAN-14
// MotionDirectorService contracts. Pure data records. Deterministic.
// ShotPlan is hashed into cognitiveBundleHash; same input → byte-identical
// ShotPlan → byte-identical render.

using System.Text.Json.Serialization;

namespace SharedLibrary.Director;

/// <summary>Engine the renderer must dispatch this shot to.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ShotEngine
{
    /// <summary>FFmpeg parallax BG/MID/FG with Ken Burns push/pull.</summary>
    Parallax2_5D = 0,
    /// <summary>Full Blender 3D scene render via CinematicRenderService.</summary>
    Cinematic3D = 1,
    /// <summary>Talking head — LivePortrait 2D (front) or SadTalker (3/4 + profile).</summary>
    TalkingCharacter2D = 2,
    /// <summary>3D rigged dialogue — Auto-Rig Pro visemes via LipSyncService /lipsync/3d.</summary>
    TalkingCharacter3D = 3,
    /// <summary>Static slideshow with dissolve — fast cuts and act transitions.</summary>
    Slideshow = 4,
    /// <summary>
    /// Tier C Phase C3 — Blender 4.x EEVEE-Next render path driven via
    /// <c>xvfb-run -a</c> (no EGL). Routed by
    /// <c>IFirstMovieEeveeXvfbDispatcher</c>. Sealed behind a feature flag —
    /// FirstMovieRenderer does not auto-route to this engine until C5.
    /// </summary>
    Eevee3D = 5,

    /// <summary>
    /// BCOS-D6 — Tier-D AI Video Filler engine (ComfyUI + LTX-Video /
    /// SVD-XT-1.1 / AnimateDiff-Lightning) per Bharat Five-Tier Local
    /// Cinematic Epic. Used for short dream/memory/montage fillers only.
    /// Routed exclusively by <c>RenderEngineRouterAdapter</c>; no legacy
    /// Original-pilot dispatcher consumes this value (Half B is quarantined).
    /// </summary>
    AiFiller = 6
}

/// <summary>Director shot type (informs camera choice + duration heuristics).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ShotType
{
    Establishing = 0,
    Wide = 1,
    Medium = 2,
    Closeup = 3,
    ExtremeCloseup = 4,
    OverTheShoulder = 5,
    PointOfView = 6,
    Insert = 7
}

/// <summary>Lens choice — passed to the renderer for FOV / DOF.</summary>
public enum Lens
{
    Wide24mm = 0,
    Standard35mm = 1,
    Portrait50mm = 2,
    Tele85mm = 3,
    Tele135mm = 4
}

/// <summary>Camera move applied over the shot duration.</summary>
public enum CameraMove
{
    Static = 0,
    PushIn = 1,
    PullOut = 2,
    PanLeft = 3,
    PanRight = 4,
    OrbitLeft = 5,
    OrbitRight = 6,
    Crane = 7,
    Handheld = 8
}

/// <summary>Cut / transition style to the next shot.</summary>
public enum CutStyle
{
    HardCut = 0,
    Dissolve = 1,
    Wipe = 2,
    Fade = 3,
    MatchCut = 4
}

/// <summary>BGM mood selector — consumed by BgmService.</summary>
public enum BgmMood
{
    Calm = 0,
    Devotional = 1,
    Tense = 2,
    Triumphant = 3,
    Mournful = 4,
    Mystical = 5,
    Action = 6,
    Reflective = 7
}

/// <summary>One row of the ShotPlan — exactly one beat → one shot.</summary>
public sealed record ShotEntry(
    [property: JsonPropertyName("index")] int Index,
    [property: JsonPropertyName("beatId")] string BeatId,
    [property: JsonPropertyName("sceneId")] string SceneId,
    [property: JsonPropertyName("engine")] ShotEngine Engine,
    [property: JsonPropertyName("shot")] ShotType Shot,
    [property: JsonPropertyName("lens")] Lens Lens,
    [property: JsonPropertyName("camera")] CameraMove Camera,
    [property: JsonPropertyName("lighting")] string Lighting,
    [property: JsonPropertyName("durationSec")] double DurationSec,
    [property: JsonPropertyName("voiceSpeaker")] string? VoiceSpeaker,
    [property: JsonPropertyName("lipsync")] bool LipSync,
    [property: JsonPropertyName("emotion")] string Emotion,
    [property: JsonPropertyName("bgmMood")] BgmMood BgmMood,
    [property: JsonPropertyName("cutToNext")] CutStyle CutToNext,
    [property: JsonPropertyName("environmentId")] string? EnvironmentId,
    [property: JsonPropertyName("characters")] IReadOnlyList<string> Characters,
    [property: JsonPropertyName("dialogue")] string? Dialogue,
    [property: JsonPropertyName("notes")] string? Notes
);

/// <summary>Director output. <c>CognitiveBundleHash</c> is SHA-256 of the canonical JSON.</summary>
public sealed record ShotPlan(
    [property: JsonPropertyName("planId")] string PlanId,
    [property: JsonPropertyName("scriptId")] string ScriptId,
    [property: JsonPropertyName("totalDurationSec")] double TotalDurationSec,
    [property: JsonPropertyName("shots")] IReadOnlyList<ShotEntry> Shots,
    [property: JsonPropertyName("cognitiveBundleHash")] string CognitiveBundleHash
);

/// <summary>Beat as consumed by the director.</summary>
public sealed record DirectorBeat(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("sceneId")] string SceneId,
    [property: JsonPropertyName("kind")] string Kind,            // "dialogue" | "action" | "establishing" | "visual" | "transition" | "revelation"
    [property: JsonPropertyName("emotion")] string Emotion,
    [property: JsonPropertyName("durationSec")] double DurationSec,
    [property: JsonPropertyName("speaker")] string? Speaker,
    [property: JsonPropertyName("characters")] IReadOnlyList<string> Characters,
    [property: JsonPropertyName("dialogueText")] string? DialogueText,
    [property: JsonPropertyName("actionDescription")] string? ActionDescription,
    [property: JsonPropertyName("visualDescription")] string? VisualDescription,
    [property: JsonPropertyName("environmentId")] string? EnvironmentId
);

public sealed record ShotPlanRequest(
    [property: JsonPropertyName("scriptId")] string ScriptId,
    [property: JsonPropertyName("beats")] IReadOnlyList<DirectorBeat> Beats,
    [property: JsonPropertyName("analysis")] ScriptAnalysis? Analysis,
    [property: JsonPropertyName("overrides")] IReadOnlyDictionary<string, ShotEngine>? Overrides
);

public sealed record ShotPlanResponse(
    [property: JsonPropertyName("plan")] ShotPlan Plan
);

// ── Analyzer contracts ──────────────────────────────────────────────────

public sealed record BeatDensityPoint(
    [property: JsonPropertyName("tSec")] double TSec,
    [property: JsonPropertyName("beatsPerMin")] double BeatsPerMin
);

public sealed record EmotionArcPoint(
    [property: JsonPropertyName("tSec")] double TSec,
    [property: JsonPropertyName("emotion")] string Emotion,
    [property: JsonPropertyName("intensity")] double Intensity   // [0..1]
);

public sealed record SpeakerShare(
    [property: JsonPropertyName("speaker")] string Speaker,
    [property: JsonPropertyName("seconds")] double Seconds,
    [property: JsonPropertyName("share")] double Share          // [0..1]
);

public sealed record ScenePacing(
    [property: JsonPropertyName("sceneId")] string SceneId,
    [property: JsonPropertyName("beatCount")] int BeatCount,
    [property: JsonPropertyName("durationSec")] double DurationSec,
    [property: JsonPropertyName("avgBeatSec")] double AvgBeatSec
);

public sealed record ScriptAnalysis(
    [property: JsonPropertyName("scriptId")] string ScriptId,
    [property: JsonPropertyName("totalBeats")] int TotalBeats,
    [property: JsonPropertyName("totalScenes")] int TotalScenes,
    [property: JsonPropertyName("totalDurationSec")] double TotalDurationSec,
    [property: JsonPropertyName("dialogueRatio")] double DialogueRatio,
    [property: JsonPropertyName("density")] IReadOnlyList<BeatDensityPoint> Density,
    [property: JsonPropertyName("emotionArc")] IReadOnlyList<EmotionArcPoint> EmotionArc,
    [property: JsonPropertyName("speakerBalance")] IReadOnlyList<SpeakerShare> SpeakerBalance,
    [property: JsonPropertyName("pacing")] IReadOnlyList<ScenePacing> Pacing
);

public sealed record AnalysisRequest(
    [property: JsonPropertyName("scriptId")] string ScriptId,
    [property: JsonPropertyName("beats")] IReadOnlyList<DirectorBeat> Beats
);

public sealed record AnalysisResponse(
    [property: JsonPropertyName("analysis")] ScriptAnalysis Analysis
);

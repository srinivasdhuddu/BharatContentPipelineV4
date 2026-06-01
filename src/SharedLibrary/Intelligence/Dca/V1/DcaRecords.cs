// Bharat Cinema OS · Tier 6.5 · E37 DCA — Deterministic Cinematic Attention.
//
// Maps a per-beat emotional intensity track into a discrete sequence of
// camera attention states (Wide/Medium/Close/Insert/Top/POV/Tracking/Crash)
// using deterministic, closed-form threshold bands. No LLM, no RNG.

using System.Collections.Generic;
using SharedLibrary.Intelligence.Brf.V1;

namespace SharedLibrary.Intelligence.Dca.V1;

public enum CameraAttentionState
{
    WideEstablish    = 1,
    Medium           = 2,
    Close            = 3,
    ExtremeClose     = 4,
    Insert           = 5,
    OverheadTop      = 6,
    PointOfView      = 7,
    TrackingFollow   = 8,
    CrashPush        = 9,
}

public sealed record AttentionBeat(
    long                 BeatId,
    LokaAnchorId         AnchorRef,
    int                  AnchorOrdinal,
    double               EmotionalIntensity,   // [0,1]
    double               PressureDelta)        // [-1,+1] frame-over-frame derivative
{
    public const double IntensityMin = 0.0;
    public const double IntensityMax = 1.0;
    public const double DeltaMin     = -1.0;
    public const double DeltaMax     =  1.0;
}

public sealed record AttentionCue(
    long                  BeatId,
    CameraAttentionState  State,
    int                   StateOrdinal,
    double                EmotionalIntensity,
    double                PressureDelta,
    long                  HoldDurationMs)
{
    public const long HoldMin = 100;
    public const long HoldMax = 60_000;
}

public sealed record CameraAttentionSchedule(
    string                              Schema,
    string                              MovieId,
    IReadOnlyList<AttentionCue>         Cues,
    IReadOnlyList<string>               ReasonTrace,
    string                              ScheduleHashBlake2bHex,
    string                              SignatureHex)
{
    public const string SchemaTag           = "cinema.dca.camera.attention.schedule.v1";
    public const int    MinCueCount         = 1;
    public const int    MaxCueCount         = 2048;
    public const int    MinReasonTraceCount = 3;
    public const int    HashHexBytes        = 64;
    public const int    StateCount          = 9;
}

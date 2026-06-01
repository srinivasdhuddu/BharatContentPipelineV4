// Bharat Cinema OS · Tier 6.5 · E46 ETS — Emotional Time Scaling.
//
// Per-beat psychological time-warp factor:
//   intensity-driven dilation up to 4x for climax beats; contraction down
//   to 0.5x for routine setup. Pure-static, closed-form.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Ets.V1;

public sealed record TimeScaleBand(
    long   BeatId,
    double EmotionalIntensity,        // [0,1]
    double WallclockMs,               // > 0
    double DilatedScreenTimeMs,       // = WallclockMs * Scale
    double Scale)                     // ∈ [ScaleMin, ScaleMax]
{
    public const double ScaleMin     = 0.5;
    public const double ScaleMax     = 4.0;
    public const double WallclockMin = 1.0;
    public const double WallclockMax = 60_000.0;
}

public sealed record EtsTimeline(
    string                          Schema,
    string                          MovieId,
    IReadOnlyList<TimeScaleBand>    Bands,
    double                          TotalWallclockMs,
    double                          TotalDilatedMs,
    IReadOnlyList<string>           ReasonTrace,
    string                          TimelineHashBlake2bHex,
    string                          SignatureHex)
{
    public const string SchemaTag           = "cinema.ets.timeline.v1";
    public const int    MinBandCount        = 1;
    public const int    MaxBandCount        = 2048;
    public const int    MinReasonTraceCount = 3;
    public const int    HashHexBytes        = 64;
}

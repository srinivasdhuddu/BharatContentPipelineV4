// Bharat Cinema OS · Tier 6.5 · E43 NES — Narrative Emergence.
//
// Story beats emerge deterministically from emotional-pressure evolution:
// the sign-changes + threshold-crossings in a per-frame emotional-pressure
// track become narrative beats (Setup/Disturbance/Rising/Climax/Falling/
// Resolution/Tag). No LLM, no learned weights.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Nes.V1;

public enum NarrativeBeatKind
{
    Setup        = 1,
    Disturbance  = 2,
    Rising       = 3,
    Climax       = 4,
    Falling      = 5,
    Resolution   = 6,
    Tag          = 7,
}

public sealed record PressureSample(
    long   FrameIndex,
    double Pressure)   // [-1, +1]
{
    public const double PressureMin = -1.0;
    public const double PressureMax =  1.0;
}

public sealed record EmergentBeat(
    long              BeatIndex,
    long              FrameIndex,
    NarrativeBeatKind Kind,
    int               KindOrdinal,
    double            PressureAtBeat,
    double            CumulativeIntensity)
{
}

public sealed record EmergentStoryArc(
    string                          Schema,
    string                          MovieId,
    long                            SampleCount,
    IReadOnlyList<EmergentBeat>     Beats,
    IReadOnlyList<string>           ReasonTrace,
    string                          ArcHashBlake2bHex,
    string                          SignatureHex)
{
    public const string SchemaTag           = "cinema.nes.story.arc.v1";
    public const int    MinBeatCount        = 2;
    public const int    MaxBeatCount        = 256;
    public const int    MinReasonTraceCount = 3;
    public const int    HashHexBytes        = 64;
    public const int    KindCount           = 7;
}

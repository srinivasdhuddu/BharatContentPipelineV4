// Bharat Cinema OS · Tier 6.3 · Stream09 VFX Symbolic Rvi (Reaction Vibration Impulse) records.

using System.Collections.Generic;
using SharedLibrary.Intelligence.Brf.V1;

namespace SharedLibrary.Intelligence.SymbolicVfx.V1;

public sealed record RviImpulse(
    ReactionHandleSlot Slot,
    int                SlotOrdinal,
    long               TimeMs,
    double             Amplitude,    // [0,1]
    double             DurationMs)   // > 0, ≤ 30000
{
    public const double AmplitudeMin = 0.0;
    public const double AmplitudeMax = 1.0;
    public const double DurationMin  = 1.0;
    public const double DurationMax  = 30_000.0;
    public const long   TimeMin      = 0;
    public const long   TimeMax      = 600_000;
}

public sealed record RviEmission(
    string                          Schema,
    string                          BeatId,
    string                          TerrainArchetypeRef,
    string                          AnchorHashHex,
    IReadOnlyList<RviImpulse>       Impulses,
    IReadOnlyList<string>           ReasonTrace,
    string                          EmissionHashBlake2bHex,
    string                          SignatureHex)
{
    public const string SchemaTag           = "cinema.vfx.symbolic.rvi.emission.v1";
    public const int    MinImpulseCount     = 1;
    public const int    MaxImpulseCount     = 512;
    public const int    MinReasonTraceCount = 3;
    public const int    HashHexBytes        = 64;
    public const int    ChannelCount        = 8;
}

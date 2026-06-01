// Bharat Cinema OS · Tier 10.2 · ACPBR Audio Score Directive record.
// Per-beat audio score parameters derived from physics field + render packet.
// Tempo, key-shift, dynamic level, percussion energy, drone density, reverb tail.
// Bound to physics not to mood-string — every value is a closed-form combinator.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrAudioScoreDirective(
    long   BeatId,
    double TempoMultiplier,      // [0.5, 2.0]   — inverse of FrameDurationMultiplier
    double KeyShiftSemitones,    // [-5, 5]      — sanctity lifts, fear depresses
    double DynamicLevel,         // [0.1, 1.0]   — chaos pushes up, peace down
    double PercussionEnergy,     // [0, 1]       — chaos × camera-shake
    double DroneDensity,         // [0, 1]       — fear/suspense backbone
    double ReverbTailSeconds,    // [0.2, 6.0]   — sanctity → cathedral, terror → dry
    string Mode);                // "silence" | "ambient" | "thematic" | "climactic"

public sealed record AcpbrAudioScoreDirectivePacket(
    string                                       Schema,
    string                                       MovieId,
    long                                         BeatCount,
    IReadOnlyList<AcpbrAudioScoreDirective>      Directives,
    IReadOnlyList<string>                        ReasonTrace,
    string                                       SourceRenderPacketHashHex,
    string                                       PacketHashBlake2bHex,
    string                                       SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.audio.score.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;

    public const double TempoMin     = 0.5,  TempoMax     = 2.0;
    public const double KeyShiftMin  = -5.0, KeyShiftMax  = 5.0;
    public const double DynamicMin   = 0.1,  DynamicMax   = 1.0;
    public const double EnergyMin    = 0.0,  EnergyMax    = 1.0;
    public const double DroneMin     = 0.0,  DroneMax     = 1.0;
    public const double ReverbMin    = 0.2,  ReverbMax    = 6.0;

    public static string ModeFor(double dynamicLevel, double percussionEnergy) =>
        (dynamicLevel, percussionEnergy) switch
        {
            ( < 0.20, _      )                 => "silence",
            ( < 0.45, _      )                 => "ambient",
            ( _,      >= 0.55)                 => "climactic",
            _                                  => "thematic",
        };
}

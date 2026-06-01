// Bharat Cinema OS · Tier 10.7 · ACPBR Performance / Voice Directive record.
// Per-character per-beat actor parameters derived from the physics-field
// render packet × caller-supplied role-reactivity weights. World-class
// gap closed: characters now have closed-form breath, pace, prosody,
// micro-expression intensity, volume, gaze focus, and body tension.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrPerformanceParam(
    string  RoleId,
    long    BeatId,
    double  BreathRateHz,           // [0.1, 1.5]
    double  SpeechPaceMultiplier,   // [0.5, 1.8]   (1.0 = baseline)
    double  PitchCentsShift,        // [-600, +600] (±6 semitones)
    double  PitchRangeSemitones,    // [1.0, 24.0]
    double  MicroExpressionIntensity,// [0.0, 1.0]
    double  VolumeDb,               // [-12.0, +6.0] dB relative to script-baseline
    double  GazeFocusFactor,        // [0.0, 1.0]
    double  BodyTensionFactor);     // [0.0, 1.0]

public sealed record AcpbrPerformanceRoleTrack(
    string                            RoleId,
    double                            ReactivityWeight,  // [0.0, 1.0]
    IReadOnlyList<AcpbrPerformanceParam> PerBeat);

public sealed record AcpbrPerformanceDirectivePacket(
    string                                      Schema,
    string                                      MovieId,
    long                                        BeatCount,
    IReadOnlyList<AcpbrPerformanceRoleTrack>    RoleTracks,
    IReadOnlyList<string>                       RoleCoverage,  // sorted ordinal
    IReadOnlyList<string>                       ReasonTrace,
    string                                      SourceRenderPacketHashHex,
    string                                      PacketHashBlake2bHex,
    string                                      SignatureHex)
{
    public const string SchemaTag            = "cinema.acpbr.performance.v1";
    public const int    HashHexBytes         = 64;
    public const int    MinReasonTraceCount  = 4;

    public const double BreathLo = 0.1, BreathHi = 1.5;
    public const double PaceLo   = 0.5, PaceHi   = 1.8;
    public const double PitchCentsLo = -600.0, PitchCentsHi = 600.0;
    public const double PitchRangeLo = 1.0,    PitchRangeHi = 24.0;
    public const double MicroLo  = 0.0, MicroHi  = 1.0;
    public const double VolumeLo = -12.0, VolumeHi = 6.0;
    public const double GazeLo   = 0.0, GazeHi   = 1.0;
    public const double BodyLo   = 0.0, BodyHi   = 1.0;
}

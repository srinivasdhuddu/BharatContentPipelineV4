// Bharat Cinema OS · Tier 10.5 · ACPBR Continuity Report record.
// Per-transition quality check between consecutive beats. Flags when the
// render packet has discontinuities that would feel jarring in cinema:
//   sudden tempo flip, light strength jump, fog mode whiplash, audio key jump.
// Each flag has a Severity {info, warn, hard}. Signed envelope so a
// distribution gate can refuse hard-severity manifests automatically.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrContinuityFlag(
    long   FromBeat,
    long   ToBeat,
    string Axis,         // "tempo" | "bloom" | "warmth" | "shake" | "fog-mode" | "audio-key"
    double FromValue,
    double ToValue,
    double Delta,
    string Severity);    // "info" | "warn" | "hard"

public sealed record AcpbrContinuityReport(
    string                              Schema,
    string                              MovieId,
    long                                BeatCount,
    long                                TransitionCount,
    int                                 InfoFlagCount,
    int                                 WarnFlagCount,
    int                                 HardFlagCount,
    IReadOnlyList<AcpbrContinuityFlag>  Flags,
    IReadOnlyList<string>               ReasonTrace,
    string                              SourceDeliveryManifestHashHex,
    string                              ReportHashBlake2bHex,
    string                              SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.continuity.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;

    // Thresholds (locked vocabulary)
    public const double TempoWarnDelta   = 0.40;  // |Δ tempo| ≥ 0.4 = warn
    public const double TempoHardDelta   = 1.00;  // ≥ 1.0 = hard
    public const double BloomWarnDelta   = 0.50;
    public const double BloomHardDelta   = 1.20;
    public const double WarmthWarnDelta  = 0.80;
    public const double WarmthHardDelta  = 1.50;
    public const double ShakeWarnDelta   = 0.20;
    public const double ShakeHardDelta   = 0.40;
    public const double AudioKeyWarnDelta = 3.0;  // semitones
    public const double AudioKeyHardDelta = 5.0;
    public const string ModeFlipWarn     = "off->heavy";   // whiplash bucket pairs
    public const string ModeFlipHard     = "heavy->off";
}

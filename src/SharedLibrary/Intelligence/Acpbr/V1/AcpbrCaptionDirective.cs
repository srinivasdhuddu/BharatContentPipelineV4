// Bharat Cinema OS · Tier 10.6 · ACPBR Caption Directive record.
// Per-beat typography+timing+position+color directive, plus multi-lane text
// lines bound INTO the signed envelope. Typography is derived from the
// physics-field render packet (bloom, warmth, shake, dolly, time-dilation)
// so "divine" beats get heavy gold-warm centered text; "chaos" beats get
// shake-stabilised lower-third text. Text content per lane is supplied by
// the caller (translation is upstream content), but the welded text is
// hashed + signed so cross-lane substitution is rejected.

using System.Collections.Generic;
using SharedLibrary.Intelligence.Cinema.V1;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrCaptionDirective(
    long          BeatId,
    int           TypographyWeight,        // 300..900 step 100 (font-weight)
    double        SizeMultiplier,          // [0.6, 1.6]
    double        FadeInSeconds,           // [0.05, 1.0]
    double        FadeOutSeconds,          // [0.05, 1.0]
    double        DisplayDurationSeconds,  // [0.5, 30.0]
    double        ColorTempBias,           // mirrors WorldAmbientWarmth
    string        Position,                // "lower-third" | "center" | "upper-third"
    string        Style);                  // "narrative" | "epiphanic" | "war-cry"

public sealed record AcpbrCaptionLaneTrack(
    string                              LaneTag,    // "N01".."N17"
    IReadOnlyList<string>               Lines);     // one entry per beat

public sealed record AcpbrCaptionDirectivePacket(
    string                                   Schema,
    string                                   MovieId,
    long                                     BeatCount,
    IReadOnlyList<AcpbrCaptionDirective>     Directives,
    IReadOnlyList<AcpbrCaptionLaneTrack>     LaneTracks,
    IReadOnlyList<string>                    LaneCoverage,  // sorted tag list
    IReadOnlyList<string>                    ReasonTrace,
    string                                   SourceRenderPacketHashHex,
    string                                   PacketHashBlake2bHex,
    string                                   SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.caption.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;

    public const int    WeightMin  = 300;
    public const int    WeightMax  = 900;
    public const double SizeLo     = 0.6;
    public const double SizeHi     = 1.6;
    public const double FadeLo     = 0.05;
    public const double FadeHi     = 1.0;
    public const double DurLo      = 0.5;
    public const double DurHi      = 30.0;
    public const double BaseBeatSeconds = 3.0;  // anchor; FrameDurationMultiplier scales

    public static readonly IReadOnlyList<string> ValidPositions =
        new[] { "lower-third", "center", "upper-third" };
    public static readonly IReadOnlyList<string> ValidStyles =
        new[] { "narrative", "epiphanic", "war-cry" };
}

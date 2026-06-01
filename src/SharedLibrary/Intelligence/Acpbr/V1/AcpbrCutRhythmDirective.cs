// Bharat Cinema OS · Tier 10.8 · ACPBR Editorial Cut-Rhythm Directive record.
// Per-transition cut decision (style + duration) closed-form from the verified
// continuity report + render-instruction packet. World-class editor reasoning
// in a signed envelope: hard cut for war beats, dissolve for sanctity beats,
// match-cut on continuous bloom/warmth, montage burst on rapid chaos.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrCutDecision(
    long    FromBeat,
    long    ToBeat,
    string  CutStyle,           // "hard" | "dissolve" | "match-cut" | "fade-to-black" | "montage-burst"
    double  CutDurationSeconds, // [0.0, 2.0]; 0.0 = pure hard cut
    double  ImpactWeight,       // [0.0, 1.0]
    string  Reason);            // short tag echoing trigger

public sealed record AcpbrCutRhythmDirectivePacket(
    string                              Schema,
    string                              MovieId,
    long                                BeatCount,
    long                                TransitionCount,
    IReadOnlyList<AcpbrCutDecision>     Decisions,
    int                                 HardCount,
    int                                 DissolveCount,
    int                                 MatchCount,
    int                                 FadeBlackCount,
    int                                 MontageCount,
    IReadOnlyList<string>               ReasonTrace,
    string                              SourceContinuityHashHex,
    string                              SourceRenderPacketHashHex,
    string                              PacketHashBlake2bHex,
    string                              SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.cut.rhythm.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;

    public const double DurLo = 0.0;
    public const double DurHi = 2.0;

    public static readonly IReadOnlyList<string> ValidStyles =
        new[] { "hard", "dissolve", "match-cut", "fade-to-black", "montage-burst" };

    // Closed-form rule names (locked vocabulary echoed in Decision.Reason).
    public const string RuleHardChaos        = "hard|chaos";          // shake delta ≥ warn
    public const string RuleDissolveSanctity = "dissolve|sanctity";   // bloom ≥ 1.2 on either side
    public const string RuleMatchCutFlow     = "match-cut|flow";      // small deltas, continuous
    public const string RuleFadeBlackGrief   = "fade-to-black|grief"; // warmth swing down + bloom drop
    public const string RuleMontageWhiplash  = "montage-burst|whiplash"; // any continuity-hard flag
}

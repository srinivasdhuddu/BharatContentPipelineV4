// Bharat Cinema OS · Tier 8.5 · ACPBR Regen-Loop Strategy Plan record.
// Per-beat retry/refinement strategy derived from MovieCompositionV5's
// consciousness + physics arc. Consumer of the ACPBR triple.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrRegenStrategyEntry(
    long                   BeatId,
    string                 DominantChannel,
    string                 PrimaryAction,           // canonical action tag
    IReadOnlyList<string>  AdjunctActions,          // physics-driven adjuncts
    double                 UrgencyScore);           // [0,1] — drives retry ordering

public sealed record AcpbrRegenStrategyPlan(
    string                              Schema,
    string                              MovieId,
    long                                BeatCount,
    IReadOnlyList<AcpbrRegenStrategyEntry> Entries,
    IReadOnlyList<string>               ReasonTrace,
    string                              SourceMovieV5HashHex,
    string                              PlanHashBlake2bHex,
    string                              SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.regen.plan.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;

    // Locked dominant-channel → primary-action mapping.
    public static readonly IReadOnlyDictionary<string, string> PrimaryActionByChannel =
        new Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            ["attention"] = "increase-focal-bokeh",
            ["awe"]       = "slow-reveal",
            ["catharsis"] = "hold-on-eyes",
            ["empathy"]   = "tight-close-up",
            ["fear"]      = "tighten-pacing",
            ["joy"]       = "warm-grade",
            ["suspense"]  = "tighten-pacing",
            ["surrender"] = "slow-reveal",
        };

    // Physics-field adjunct thresholds (locked).
    public const double ChaosAdjunctThreshold       = 0.65; // → "stabilize-frame"
    public const double SanctityAdjunctThreshold    = 0.60; // → "bloom-bias"
    public const double GravityBendAdjunctThreshold = 0.65; // → "dolly-pull-focal"
    public const double TimeDilationSlowThreshold   = 1.40; // → "extend-shot-length"
    public const double TimeDilationFastThreshold   = 0.75; // → "cut-shorter"

    public static IReadOnlyList<string> CanonicalAdjunctTags = new[]
    {
        "stabilize-frame", "bloom-bias", "dolly-pull-focal",
        "extend-shot-length", "cut-shorter",
    };
}

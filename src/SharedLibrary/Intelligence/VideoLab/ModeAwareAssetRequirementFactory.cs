// VL.cog.reuse.mode — Mode-aware + kind-weighted AssetRequirement factory.
//
// Closes the architecture-review gap called out after VL.cog.mode landed:
//
//     "You have mode-aware cost… now you must make reuse mode-aware or
//      your system will lie to itself."
//
// Stage 2 (RenderMode planning) → Stage 3 (Asset planning) was wired for
// COST (EtaCalculator now reads JobRenderModeProfile.WeightedFullRenderMs)
// but NOT for QUALITY: AssetReuseEngine still applied the default 0.92/0.85
// thresholds to every slot regardless of whether the scene was a draft
// slideshow or a Blender hero shot. That's inconsistent — the same engine
// would happily reuse a 0.86-similarity asset for a Blender close-up.
//
// This file is the bridge. It composes:
//   1. Mode threshold table from RenderModeBudgets
//      (Slideshow=0.85, Cinematic=0.92, Blender=0.95)
//   2. Asset-KIND weighting (the reviewer's bonus optimization)
//      Characters get FULL mode threshold; backgrounds get a relaxation
//      because bg drift is far less visible than a character's face/hands.
//
// Design principles:
//   - NON-BREAKING: AssetReuseEngine and its 23 tests are untouched. The
//     engine still reads requirement.MinSimilarity/MinSoftSimilarity. The
//     factory just produces requirements with smarter pre-filled values.
//   - Pure: no I/O, no clock, deterministic. Same (mode, kind) input →
//     byte-identical AssetRequirement output.
//   - Invariant-preserving: Soft thresholds NEVER exceed strict thresholds
//     after weighting (clamped via Math.Min).
//   - Discoverable: ResolvedThresholds(mode, kind) is callable directly so
//     the operator UI can show "Blender character ≥ 0.95 / 0.90".
//
// Architecture-review §"asset-type weighting":
//     Scene = Blender
//     BUT
//     Background = reusable (lower threshold)
//     Character  = strict (higher threshold)
//
// → Implemented as multiplicative kind weights applied to mode thresholds.

using System;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Per-asset-kind multiplier on top of the mode threshold. Tighter kinds
/// (character, prop) keep the full mode bar; looser kinds (background,
/// ambient audio) relax it slightly.
/// </summary>
public static class AssetKindWeighting
{
    // Canonical kind strings — match AssetRequirement.Kind values used
    // throughout AssetReuseEngineTests and AssetIntelligenceService.
    public const string Character  = "character";
    public const string Background = "background";
    public const string Prop       = "prop";
    public const string Audio      = "audio";

    /// <summary>
    /// Multiplicative weight applied to the mode-derived threshold.
    /// Returns 1.00 (no relaxation) for unknown kinds — safe default.
    /// </summary>
    public static double Weight(string kind)
    {
        if (string.IsNullOrWhiteSpace(kind)) return 1.00;
        return kind.Trim().ToLowerInvariant() switch
        {
            Character  => 1.00, // hero focus — full strictness
            Prop       => 0.97, // close-up but rarely the centre
            Background => 0.92, // bg drift least visible
            Audio      => 0.95, // ambient drift forgiving
            _          => 1.00, // unknown → strict by default
        };
    }
}

/// <summary>
/// Resolved threshold quartet for a given (mode, kind) combo. Pure value
/// type — useful for operator UIs and debug logs without going through the
/// full AssetRequirement record.
/// </summary>
/// <param name="MinSimilarity">Strict similarity floor — pass = AssetReuseDecision.Reuse eligible.</param>
/// <param name="MinSuitability">Strict suitability floor — both must pass for strict Reuse.</param>
/// <param name="MinSoftSimilarity">Soft similarity floor — pass = SoftReuse eligible (operator micro-adjust).</param>
/// <param name="MinSoftSuitability">Soft suitability floor.</param>
public sealed record ResolvedAssetThresholds(
    double MinSimilarity,
    double MinSuitability,
    double MinSoftSimilarity,
    double MinSoftSuitability);

public static class ModeAwareAssetRequirementFactory
{
    /// <summary>
    /// Build a <see cref="ResolvedAssetThresholds"/> for the (mode, kind)
    /// pair. Pure: no allocation beyond the returned record.
    /// </summary>
    /// <remarks>
    /// Algorithm (locked):
    ///   1. modeStrictSim = RenderModeBudgets.SuggestedMinSimilarity(mode)
    ///   2. modeStrictSuit = RenderModeBudgets.SuggestedMinSuitability(mode)
    ///   3. modeSoftSim/Suit = AssetReuseEngine.DefaultMinSoft* (constant
    ///      0.80 — review-pinned)
    ///   4. weight = AssetKindWeighting.Weight(kind)
    ///   5. strictSim = modeStrictSim × weight
    ///      strictSuit = modeStrictSuit × weight
    ///      softSim    = min(modeSoftSim × weight, strictSim)   // invariant
    ///      softSuit   = min(modeSoftSuit × weight, strictSuit) // invariant
    /// The min-clamp guarantees the engine's pre-condition that
    /// MinSoftSimilarity ≤ MinSimilarity always holds, even for very
    /// aggressive future kind weights.
    /// </remarks>
    public static ResolvedAssetThresholds ResolvedThresholds(RenderMode mode, string kind)
    {
        var modeStrictSim  = RenderModeBudgets.SuggestedMinSimilarity(mode);
        var modeStrictSuit = RenderModeBudgets.SuggestedMinSuitability(mode);
        var modeSoftSim    = AssetReuseEngine.DefaultMinSoftSimilarity;
        var modeSoftSuit   = AssetReuseEngine.DefaultMinSoftSuitability;

        var weight = AssetKindWeighting.Weight(kind);

        var strictSim  = modeStrictSim  * weight;
        var strictSuit = modeStrictSuit * weight;
        var softSim    = Math.Min(modeSoftSim  * weight, strictSim);
        var softSuit   = Math.Min(modeSoftSuit * weight, strictSuit);

        return new ResolvedAssetThresholds(strictSim, strictSuit, softSim, softSuit);
    }

    /// <summary>
    /// Build an <see cref="AssetRequirement"/> with thresholds resolved from
    /// (mode, kind). All other fields fall through to <see cref="AssetRequirement"/>'s
    /// defaults (RegenerationAttempts=0, MaxRegenerationAttempts=3).
    /// </summary>
    /// <remarks>
    /// Composition: the produced requirement plugs straight into
    /// <see cref="AssetReuseEngine.Decide"/> — the engine's policy code
    /// stays untouched. This keeps the change surgical and the existing
    /// 23 reuse tests green.
    /// </remarks>
    public static AssetRequirement ForMode(
        string slotId,
        string kind,
        RenderMode mode,
        int regenerationAttempts = 0,
        int maxRegenerationAttempts = 3)
    {
        if (string.IsNullOrWhiteSpace(slotId)) throw new ArgumentException("slotId required", nameof(slotId));
        if (string.IsNullOrWhiteSpace(kind))   throw new ArgumentException("kind required",   nameof(kind));

        var t = ResolvedThresholds(mode, kind);

        return new AssetRequirement(
            SlotId:                  slotId,
            Kind:                    kind,
            MinSimilarity:           t.MinSimilarity,
            MinSuitability:          t.MinSuitability,
            MinSoftSimilarity:       t.MinSoftSimilarity,
            MinSoftSuitability:      t.MinSoftSuitability,
            RegenerationAttempts:    regenerationAttempts,
            MaxRegenerationAttempts: maxRegenerationAttempts);
    }
}

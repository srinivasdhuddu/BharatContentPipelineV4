// BCOS-D6 â€” Bharat Cinema OS Director, Phase 6.
// Per-shot tier model + classifier + render-engine router adapter binding the
// Bharat Five-Tier Local Cinematic Epic (KAN-43/47/62/67/71).
//
// Reason-trace namespace: VL.cog.dir.render.route
//
// Charter contract:
//   * Sealed records, primary-constructor only. No body validators.
//   * Pure-static logic (no DI, no IO, no time).
//   * Deterministic: same input â†’ byte-identical verdict + reason string.
//   * NO silent fallback. Every refusal carries Ns-prefixed reason.
//   * NO EGL ever (Tier C is EEVEE-via-xvfb).
//   * 5-min per-shot wall-clock budget is sacred.
//   * Tier-E (photoreal Cycles) hard-clamped to â‰¤1 shot per FilmId.
//   * Substrate-only: imports nothing outside SharedLibrary.

using System.Text.Json.Serialization;

namespace SharedLibrary.Director;

/// <summary>
/// One of the five locked tiers from the Bharat Five-Tier Local Cinematic Epic
/// (<c>docs/EPIC_FIVE_TIERS.md</c>, KAN-43/47/62/67/71). Every shot in a
/// Bharat Cinema OS journey film maps to exactly one tier; no shot is tier-less,
/// no shot is multi-tier, no silent fallback is permitted.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ShotTier
{
    /// <summary>Tier A â€” Image-Animation Reels (Slideshow / Ken Burns). KAN-43.</summary>
    A_Slideshow = 0,

    /// <summary>Tier B â€” 2.5D Parallax Storytelling + 2D talking heads. KAN-47.</summary>
    B_Parallax25D = 1,

    /// <summary>Tier C â€” Stylised 3D EEVEE-Next via xvfb (NO EGL) + 3D talking. KAN-62 + KAN-37.</summary>
    C_EeveeXvfb = 2,

    /// <summary>Tier D â€” AI Video Fillers (ComfyUI + LTX-Video). KAN-67.</summary>
    D_AiFiller = 3,

    /// <summary>Tier E â€” Photoreal Cycles hero shot (clamped â‰¤1 per FilmId). KAN-71.</summary>
    E_PhotorealCycles = 4
}

/// <summary>
/// Classifier outcome for a single <see cref="ShotEntry"/>. <c>Tier</c> is
/// populated iff <c>Ok</c> is true. <c>Reason</c> is always populated and
/// always carries the <c>VL.cog.dir.render.route</c> namespace prefix.
/// </summary>
public sealed record ShotTierVerdict(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("shotIndex")] int ShotIndex,
    [property: JsonPropertyName("tier")] ShotTier? Tier,
    [property: JsonPropertyName("reason")] string Reason
);

/// <summary>
/// Per-film route budget. Five-Tier non-negotiable: per-shot wall-clock â‰¤ 5 min,
/// Tier-E shot count â‰¤ 1. Values are explicit and fixed; the router refuses on
/// any breach with an Ns-prefixed reason. Fixture default:
/// <c>new FilmRouteBudget(300.0, 1)</c>.
/// </summary>
public sealed record FilmRouteBudget(
    [property: JsonPropertyName("maxPerShotWallclockSec")] double MaxPerShotWallclockSec,
    [property: JsonPropertyName("maxTierEShotCount")] int MaxTierEShotCount
);

/// <summary>
/// Per-shot route decision emitted by <see cref="RenderEngineRouterAdapter"/>.
/// </summary>
public sealed record ShotRouteOutcome(
    [property: JsonPropertyName("shotIndex")] int ShotIndex,
    [property: JsonPropertyName("accepted")] bool Accepted,
    [property: JsonPropertyName("tier")] ShotTier? Tier,
    [property: JsonPropertyName("engine")] ShotEngine Engine,
    [property: JsonPropertyName("lipSyncRequested")] bool LipSyncRequested,
    [property: JsonPropertyName("lipSyncWillApply")] bool LipSyncWillApply,
    [property: JsonPropertyName("reason")] string Reason
);

/// <summary>
/// Aggregated route outcome for an entire <see cref="ShotPlan"/>. <c>Ok</c> is
/// true iff every shot was accepted and no plan-wide cap (Tier-E â‰¤ N) was
/// violated. <c>Refusal</c> carries the first plan-wide refusal reason when
/// <c>Ok</c> is false; per-shot reasons live inside each <see cref="ShotRouteOutcome"/>.
/// </summary>
public sealed record RouteOutcome(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("shotOutcomes")] IReadOnlyList<ShotRouteOutcome> ShotOutcomes,
    [property: JsonPropertyName("tierEShotCount")] int TierEShotCount,
    [property: JsonPropertyName("refusal")] string? Refusal
);

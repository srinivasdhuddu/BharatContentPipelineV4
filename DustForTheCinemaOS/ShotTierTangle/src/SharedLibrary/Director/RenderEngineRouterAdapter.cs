// BCOS-D6 — Bharat Cinema OS Director, Phase 6.
// Pure-static render-engine router adapter. Single legal gateway from a
// ShotPlan to per-shot route decisions. NO silent fallback. NO bypass.
//
// Reason-trace namespace: VL.cog.dir.render.route
//
// Enforces Five-Tier non-negotiables:
//   1. Every shot maps to exactly one tier (via ShotTierClassifier).
//   2. Per-shot wall-clock estimate ≤ FilmRouteBudget.MaxPerShotWallclockSec
//      (default 300 s — the sacred 5-min budget).
//   3. Tier-E (photoreal Cycles) shot count ≤ FilmRouteBudget.MaxTierEShotCount
//      (default 1).
//   4. LipSync-requested shots are routed to lip-sync-capable tiers only —
//      otherwise refused with an explicit reason (no silent drop, no
//      false-flag like the RealParallax2_5DEngine regression that brother
//      caught last night).
//
// Wall-clock estimate is taken from ShotEntry.DurationSec — the deterministic
// declared duration. This is the plan-time estimate; the actual render-time
// guard lives in the render adapter (out of scope for D6).

namespace SharedLibrary.Director;

/// <summary>
/// Pure-static adapter between a planned <see cref="ShotPlan"/> and the
/// per-shot render-engine route. The ONLY legal way to map a shot to a render
/// engine in the Bharat Cinema OS director path. Substrate-only — no DI, no IO.
/// </summary>
public static class RenderEngineRouterAdapter
{
    private const string Ns = "VL.cog.dir.render.route";

    /// <summary>
    /// Sealed canonical default budget (5-min/shot, ≤1 Tier-E shot/film).
    /// </summary>
    public static FilmRouteBudget DefaultBudget { get; } = new(
        MaxPerShotWallclockSec: 300.0,
        MaxTierEShotCount: 1);

    /// <summary>
    /// Route a plan against a budget. Result is deterministic in input.
    /// </summary>
    public static RouteOutcome Route(ShotPlan plan, FilmRouteBudget budget)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(budget);

        var outcomes = new List<ShotRouteOutcome>(plan.Shots.Count);
        int tierE = 0;
        bool anyShotRefused = false;
        string? firstRefusal = null;

        for (int i = 0; i < plan.Shots.Count; i++)
        {
            var shot = plan.Shots[i];
            var verdict = ShotTierClassifier.Classify(shot);

            if (!verdict.Ok || verdict.Tier is null)
            {
                outcomes.Add(new ShotRouteOutcome(
                    ShotIndex: shot.Index,
                    Accepted: false,
                    Tier: null,
                    Engine: shot.Engine,
                    LipSyncRequested: shot.LipSync,
                    LipSyncWillApply: false,
                    Reason: verdict.Reason));
                anyShotRefused = true;
                firstRefusal ??= verdict.Reason;
                continue;
            }

            var tier = verdict.Tier.Value;

            // 5-min/shot wall-clock budget — sacred.
            if (shot.DurationSec > budget.MaxPerShotWallclockSec)
            {
                var refusal = $"{Ns}|wallclock-overage:{shot.DurationSec:F1}s>{budget.MaxPerShotWallclockSec:F1}s:{shot.BeatId}";
                outcomes.Add(new ShotRouteOutcome(
                    ShotIndex: shot.Index,
                    Accepted: false,
                    Tier: tier,
                    Engine: shot.Engine,
                    LipSyncRequested: shot.LipSync,
                    LipSyncWillApply: false,
                    Reason: refusal));
                anyShotRefused = true;
                firstRefusal ??= refusal;
                continue;
            }

            // Lip-sync honesty gate — no silent false-flag.
            bool lipSyncCapable = tier.IsLipSyncCapable();
            if (shot.LipSync && !lipSyncCapable)
            {
                var refusal = $"{Ns}|lipsync-tier-incapable:tier-{TierTag(tier)}:{shot.BeatId}";
                outcomes.Add(new ShotRouteOutcome(
                    ShotIndex: shot.Index,
                    Accepted: false,
                    Tier: tier,
                    Engine: shot.Engine,
                    LipSyncRequested: true,
                    LipSyncWillApply: false,
                    Reason: refusal));
                anyShotRefused = true;
                firstRefusal ??= refusal;
                continue;
            }

            if (tier == ShotTier.E_PhotorealCycles) tierE++;

            outcomes.Add(new ShotRouteOutcome(
                ShotIndex: shot.Index,
                Accepted: true,
                Tier: tier,
                Engine: shot.Engine,
                LipSyncRequested: shot.LipSync,
                LipSyncWillApply: shot.LipSync && lipSyncCapable,
                Reason: verdict.Reason));
        }

        // Plan-wide Tier-E clamp.
        if (tierE > budget.MaxTierEShotCount)
        {
            var refusal = $"{Ns}|tier-e-clamp-violated:{tierE}>{budget.MaxTierEShotCount}:{plan.PlanId}";
            return new RouteOutcome(
                Ok: false,
                ShotOutcomes: outcomes,
                TierEShotCount: tierE,
                Refusal: refusal);
        }

        return new RouteOutcome(
            Ok: !anyShotRefused,
            ShotOutcomes: outcomes,
            TierEShotCount: tierE,
            Refusal: anyShotRefused ? firstRefusal : null);
    }

    /// <summary>
    /// Convenience: route against the canonical 5-min / ≤1-Tier-E budget.
    /// </summary>
    public static RouteOutcome RouteDefault(ShotPlan plan) => Route(plan, DefaultBudget);

    private static string TierTag(ShotTier tier) => tier switch
    {
        ShotTier.A_Slideshow       => "a",
        ShotTier.B_Parallax25D     => "b",
        ShotTier.C_EeveeXvfb       => "c",
        ShotTier.D_AiFiller        => "d",
        ShotTier.E_PhotorealCycles => "e",
        _ => "?"
    };
}

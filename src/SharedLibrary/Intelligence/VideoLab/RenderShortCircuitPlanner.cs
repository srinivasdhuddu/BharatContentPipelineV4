// VL.cog.shortcircuit — Innovation 4.5: Cache-Hit Short-Circuit.
//
// Innovation 4.2 (Cinematic DNA Fingerprint) gave us the LOOKUP — every
// plan now carries a fingerprint and a cache-hit flag. But a hit is only
// observability until somebody DECIDES, "skip the render and copy the
// prior MP4". This planner is that decision — pure, testable, with hard
// guards so we never serve a stale or mismatched render.
//
// Pure projection. No I/O, no clock except the one passed in for the
// staleness check. The CONTROLLER (or, eventually, the lifecycle gate)
// calls Plan(), looks at the verdict, and either skips render dispatch
// or proceeds to the normal RenderEngineRouter path.
//
// Locked properties (test-pinned):
//
//   1. PURE — same inputs (incl. nowUtc), same decision.
//   2. NULL HIT ⇒ NoCacheHit verdict (never throws, never short-circuits).
//   3. INTENT GUARD — by default a hit whose intent ≠ request intent is
//      BlockedByIntentMismatch (never short-circuit a stylistic mismatch,
//      even when the fingerprint happens to collide).
//   4. STALENESS GUARD — when policy.MaxCacheAge is set, hits older than
//      the threshold are BlockedByStaleness.
//   5. SAVINGS GUARD — when policy.MinEstimatedSavingsMs > 0, hits whose
//      estimated savings (plan.Eta.P50Ms − copy-cost) fall below the
//      threshold are BlockedByPolicy. Lets us tune for "render anyway
//      when the savings are trivial."
//   6. SHOULD-SHORT-CIRCUIT — convenience getter on the decision is true
//      iff Verdict == Approved. Caller never has to enum-compare.

using System;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Stable verdict ordinals. NEVER reorder — persisted in metrics/logs.
/// </summary>
public enum RenderShortCircuitVerdict
{
    NoCacheHit              = 0,
    Approved                = 1,
    BlockedByIntentMismatch = 2,
    BlockedByStaleness      = 3,
    BlockedByPolicy         = 4,
}

/// <summary>
/// Tunable guards around the cache-hit short-circuit. Defaults are
/// production-safe: exact intent match, no staleness limit, no savings
/// floor. Override per-deployment via DI / config.
/// </summary>
public sealed record RenderShortCircuitPolicy(
    bool RequireExactIntentMatch = true,
    TimeSpan? MaxCacheAge = null,
    long MinEstimatedSavingsMs = 0,
    long EstimatedCopyCostMs = 500)
{
    public static RenderShortCircuitPolicy Default { get; } = new();
}

/// <summary>
/// One short-circuit decision for one fingerprint lookup.
/// </summary>
public sealed record RenderShortCircuitDecision(
    RenderShortCircuitVerdict Verdict,
    string Fingerprint,
    Guid? SourceJobId,
    DateTimeOffset? CachedAtUtc,
    long? CachedActualWallTimeMs,
    long EstimatedSavingsMs,
    string Reason)
{
    /// <summary>Convenience: the caller short-circuits iff this is true.</summary>
    public bool ShouldShortCircuit => Verdict == RenderShortCircuitVerdict.Approved;
}

/// <summary>
/// Pure planner. Decides whether the orchestrator should skip render
/// dispatch and serve the cached MP4 instead.
/// </summary>
public static class RenderShortCircuitPlanner
{
    public static RenderShortCircuitDecision Plan(
        string fingerprint,
        UserRenderIntent intent,
        JobCognitivePlan plan,
        RenderOutputCacheEntry? hit,
        RenderShortCircuitPolicy? policy = null,
        DateTimeOffset? nowUtc = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Plan(fingerprint, intent, plan.Eta.P50Ms, hit, policy, nowUtc);
    }

    /// <summary>
    /// Overload that takes the predicted P50 directly — used by callers
    /// that don't have a fully-projected JobCognitivePlan in scope (e.g.
    /// the /short-circuit endpoint).
    /// </summary>
    public static RenderShortCircuitDecision Plan(
        string fingerprint,
        UserRenderIntent intent,
        double predictedP50Ms,
        RenderOutputCacheEntry? hit,
        RenderShortCircuitPolicy? policy = null,
        DateTimeOffset? nowUtc = null)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
            throw new ArgumentException("fingerprint required.", nameof(fingerprint));
        policy ??= RenderShortCircuitPolicy.Default;
        var now = nowUtc ?? DateTimeOffset.UtcNow;

        // Guard 1 — no cache row. Never short-circuit, never throw.
        if (hit is null)
        {
            return new RenderShortCircuitDecision(
                Verdict:                RenderShortCircuitVerdict.NoCacheHit,
                Fingerprint:            fingerprint,
                SourceJobId:            null,
                CachedAtUtc:            null,
                CachedActualWallTimeMs: null,
                EstimatedSavingsMs:     0,
                Reason:                 "No cached render exists for this fingerprint.");
        }

        // Guard 2 — intent must match (default). We never serve a Slideshow
        // MP4 when the caller asked for Parallax2_5D, even though the
        // fingerprint algorithm folds intent in. This guard exists for
        // forward-compatibility: if a future schema bump weakens intent's
        // role in the fingerprint, this guard still keeps the surface safe.
        if (policy.RequireExactIntentMatch && hit.Intent != intent)
        {
            return new RenderShortCircuitDecision(
                Verdict:                RenderShortCircuitVerdict.BlockedByIntentMismatch,
                Fingerprint:            fingerprint,
                SourceJobId:            hit.SourceJobId,
                CachedAtUtc:            hit.CompletedAtUtc,
                CachedActualWallTimeMs: hit.ActualWallTimeMs,
                EstimatedSavingsMs:     0,
                Reason:                 $"Cached render's intent ({hit.Intent}) does not match request ({intent}).");
        }

        // Guard 3 — staleness window.
        if (policy.MaxCacheAge is { } maxAge)
        {
            var age = now - hit.CompletedAtUtc;
            if (age > maxAge)
            {
                return new RenderShortCircuitDecision(
                    Verdict:                RenderShortCircuitVerdict.BlockedByStaleness,
                    Fingerprint:            fingerprint,
                    SourceJobId:            hit.SourceJobId,
                    CachedAtUtc:            hit.CompletedAtUtc,
                    CachedActualWallTimeMs: hit.ActualWallTimeMs,
                    EstimatedSavingsMs:     0,
                    Reason:                 $"Cached render is {age.TotalDays:0.0}d old (max {maxAge.TotalDays:0.0}d).");
            }
        }

        // Estimated savings = the predicted ETA we WOULD have paid, minus
        // the bounded copy-cost of streaming bytes from the cached MP4.
        // Use predictedP50Ms as the would-have-paid baseline.
        var p50 = (long)Math.Max(0, Math.Round(predictedP50Ms));
        var savings = Math.Max(0, p50 - policy.EstimatedCopyCostMs);

        // Guard 4 — savings floor. Tiny savings (e.g. 200ms slideshow) may
        // not be worth the operational complexity; let policy say so.
        if (savings < policy.MinEstimatedSavingsMs)
        {
            return new RenderShortCircuitDecision(
                Verdict:                RenderShortCircuitVerdict.BlockedByPolicy,
                Fingerprint:            fingerprint,
                SourceJobId:            hit.SourceJobId,
                CachedAtUtc:            hit.CompletedAtUtc,
                CachedActualWallTimeMs: hit.ActualWallTimeMs,
                EstimatedSavingsMs:     savings,
                Reason:                 $"Estimated savings {savings}ms below threshold {policy.MinEstimatedSavingsMs}ms.");
        }

        // All guards pass — short-circuit approved.
        var ageHours = (now - hit.CompletedAtUtc).TotalHours;
        return new RenderShortCircuitDecision(
            Verdict:                RenderShortCircuitVerdict.Approved,
            Fingerprint:            fingerprint,
            SourceJobId:            hit.SourceJobId,
            CachedAtUtc:            hit.CompletedAtUtc,
            CachedActualWallTimeMs: hit.ActualWallTimeMs,
            EstimatedSavingsMs:     savings,
            Reason:                 $"Cache hit: source={hit.SourceJobId}, age={ageHours:0.0}h, savings={savings}ms.");
    }
}

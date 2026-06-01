// Tier-C · Phase C8 — TierCRouterClampPolicy.
//
// Final-seal stage 1 deliverable from docs/TIER_C_REAL_LOCK_PLAN.md
// Phase C8 + Jira KAN-80: prove Tier-C cannot regress to Cycles.
//
// Lock plan invariants this primitive captures:
//   * Every shot in a Tier-C reel MUST route to ShotEngine.Eevee3D.
//   * ShotEngine.Cinematic3D (Cycles) is allowed ONLY as a hero shot
//     and ONLY ≤ 1 per reel — the cap is the Tier-E policy carve-out.
//   * Other 2D / talking-head engines (Parallax2_5D, Slideshow,
//     TalkingCharacter*) are not Tier-C engines at all.
//   * A "Cycles whole-video" plan (every shot Cinematic3D) MUST be
//     refused — RouterPolicyViolation.
//
// This primitive is the gate-only seal companion to C5/C6/C7. It does
// not modify RenderEngineRouter itself — the operator wires
// `TierCRouterClampPolicy.Validate(...)` at the dispatcher boundary
// after FiveTier suite lands. Charter rule #12: declared deviation.
//
// Reason-trace namespace: tierc.router.clamp.<axis>.
// Pure stateless static class. Sealed primary-ctor records.

using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Director;

namespace IntegrationTests.TierC;

/// <summary>
/// Per-shot routing decision the dispatcher hands back to the gate.
/// <see cref="ShotIndex"/> is 1-based (matches manifest sidecar
/// <c>cyclesShotIndices</c> from C6 spec).
/// </summary>
public sealed record TierCShotAssignment(
    int         ShotIndex,
    ShotEngine  Engine);

/// <summary>Verdict of <see cref="TierCRouterClampPolicy"/>.</summary>
public sealed record RouterClampVerdict(
    bool                    IsClamped,
    IReadOnlyList<int>      CyclesShotIndices,
    IReadOnlyList<string>   Violations,
    string                  Reason);

/// <summary>
/// Thrown by <see cref="TierCRouterClampPolicy.AssertClamped"/> when
/// a Tier-C plan violates the clamp. Operator-side dispatcher wires
/// this so a "Cycles whole-video" job dies at routing time, not at
/// minute 30 of a placeholder render.
/// </summary>
public sealed class RouterPolicyViolationException : Exception
{
    public IReadOnlyList<string> Violations { get; }

    public RouterPolicyViolationException(string message, IReadOnlyList<string> violations)
        : base(message)
    {
        Violations = violations ?? Array.Empty<string>();
    }
}

public static class TierCRouterClampPolicy
{
    /// <summary>Reason-trace namespace echoed in every verdict / throw.</summary>
    public const string Ns = "tierc.router.clamp";

    /// <summary>
    /// EPIC pillar-1 cap: at most this many Cinematic3D (Cycles) hero
    /// shots per Tier-C reel. Mirrors Phase C6
    /// <see cref="TierCStorySpec.MaxCyclesShotIndices"/>.
    /// </summary>
    public const int MaxCyclesShotsPerReel = 1;

    /// <summary>
    /// Engines that are categorically forbidden in a Tier-C reel —
    /// they belong to Tier A / B / D / E. Allowed engines for Tier-C
    /// are <see cref="ShotEngine.Eevee3D"/> and (capped)
    /// <see cref="ShotEngine.Cinematic3D"/>.
    /// </summary>
    public static readonly IReadOnlyList<ShotEngine> ForbiddenEngines = new[]
    {
        ShotEngine.Parallax2_5D,
        ShotEngine.Slideshow,
        ShotEngine.TalkingCharacter2D,
        ShotEngine.TalkingCharacter3D,
    };

    /// <summary>
    /// Validate the routing decisions against the Tier-C clamp.
    /// Pure function, no I/O. Returns a verdict listing every
    /// violation separately so failures are immediately diagnosable.
    /// </summary>
    public static RouterClampVerdict Validate(IEnumerable<TierCShotAssignment> assignments)
    {
        if (assignments is null)
            throw new ArgumentNullException(nameof(assignments));

        var list = assignments.ToArray();
        if (list.Length == 0)
            throw new ArgumentException(
                $"[{Ns}.empty] Tier-C plan must contain at least one shot",
                nameof(assignments));

        var violations = new List<string>();

        // Axis 1: forbidden engines.
        foreach (var a in list)
        {
            if (ForbiddenEngines.Contains(a.Engine))
                violations.Add(
                    $"[{Ns}.engine] shot={a.ShotIndex} engine={a.Engine} not allowed in Tier-C " +
                    "(allowed: Eevee3D, capped Cinematic3D)");
        }

        // Axis 2: Cycles cap (≤ MaxCyclesShotsPerReel).
        var cyclesIdx = list
            .Where(a => a.Engine == ShotEngine.Cinematic3D)
            .Select(a => a.ShotIndex)
            .OrderBy(i => i)
            .ToArray();

        if (cyclesIdx.Length > MaxCyclesShotsPerReel)
            violations.Add(
                $"[{Ns}.cyclesCap] {cyclesIdx.Length} Cinematic3D shots exceed cap " +
                $"{MaxCyclesShotsPerReel} (indices=[{string.Join(",", cyclesIdx)}])");

        // Axis 3: whole-video Cycles refusal.
        // (Distinct violation tag so callers can tell "1 over cap" from
        //  "every shot is Cycles" — the latter is the hard refusal.)
        if (cyclesIdx.Length == list.Length && list.Length > 1)
            violations.Add(
                $"[{Ns}.wholeVideoCycles] every shot routed to Cinematic3D " +
                "(refused — Tier-C is EEVEE-first; Cycles is hero-only)");

        var ok = violations.Count == 0;
        var reason = ok
            ? $"[{Ns}.clamped] shots={list.Length} cyclesShotIndices=[{string.Join(",", cyclesIdx)}] all green"
            : $"[{Ns}.violated] shots={list.Length} violations={violations.Count}";

        return new RouterClampVerdict(ok, cyclesIdx, violations, reason);
    }

    /// <summary>
    /// Throws <see cref="RouterPolicyViolationException"/> if the plan
    /// is not clamped. Wires straight into a dispatcher boundary
    /// guard. For a verdict-style result use <see cref="Validate"/>.
    /// </summary>
    public static void AssertClamped(IEnumerable<TierCShotAssignment> assignments)
    {
        var v = Validate(assignments);
        if (!v.IsClamped)
            throw new RouterPolicyViolationException(v.Reason, v.Violations);
    }
}

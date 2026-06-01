// Bharat Cinema OS · Stage-1 Development · E0.5.S5 — Aggregator + Gate.
//
// Combines the 13 axis verdicts into one of the four aggregate
// verdicts declared in S1. Pure-static. Honours CIL #2 (cache key)
// and CIL #4 (privacy budget).
//
// Charter §5 Ns echoed in Reason. §6 sealed records. §7 stateless.

using System;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Pure-static Self-Cert gate: 13 axis verdicts → 1 aggregate verdict
/// + CacheKeyHex. The aggregator is the only place that interprets
/// individual verdicts; downstream (S6 receipt assembler) just signs
/// the result.
/// </summary>
public static class SelfCertAggregator
{
    public const string Ns = "cinema.dev.selfcert.aggregate";

    /// <summary>
    /// Default regen-eligible axes — failures here can plausibly be
    /// fixed by re-rendering with a different seed.
    /// </summary>
    public static readonly ImmutableArray<string> DefaultRegenEligibleAxes
        = ImmutableArray.Create(
            SelfCertAxis.VideoMotionEnergy,
            SelfCertAxis.VideoFrozenFrame,
            SelfCertAxis.VideoExposure,
            SelfCertAxis.AudioLufs,
            SelfCertAxis.AudioTruePeak);

    public static SelfCertAggregateResult Aggregate(
        ImmutableArray<SelfCertVerdict> perAxis,
        SelfCertAggregateInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (perAxis.IsDefault) throw new ArgumentNullException(nameof(perAxis));

        var cacheKey = SelfCertCacheKey.Compute(
            inputs.Seed,
            inputs.ModelVersionWeightsHash,
            perAxis,
            inputs.RegenAttempts);

        // Rule 1 — privacy frozen or any axis frozen → AggregateFrozen.
        var anyFrozen = perAxis.Any(v => v.Verdict == SelfCertAxis.VerdictFrozen);
        if (inputs.PrivacyFrozen || anyFrozen)
        {
            var why = inputs.PrivacyFrozen ? "privacy-budget-frozen" : "axis-frozen";
            return new SelfCertAggregateResult(
                SelfCertAxis.AggregateFrozen,
                RegenAxis: null,
                CacheKeyHex: cacheKey,
                Reason: $"{Ns}|verdict={SelfCertAxis.AggregateFrozen}|reason={why}");
        }

        var fails = perAxis.Where(v => v.Verdict == SelfCertAxis.VerdictFail).ToArray();

        // Rule 2a — zero fails → AggregatePass.
        if (fails.Length == 0)
        {
            return new SelfCertAggregateResult(
                SelfCertAxis.AggregatePass,
                RegenAxis: null,
                CacheKeyHex: cacheKey,
                Reason: $"{Ns}|verdict={SelfCertAxis.AggregatePass}|fails=0");
        }

        // Rule 2b — exactly 1 fail on an eligible axis with attempts left.
        var eligible = inputs.RegenEligibleAxes.IsDefault
            ? DefaultRegenEligibleAxes
            : inputs.RegenEligibleAxes;

        if (fails.Length == 1
            && eligible.Contains(fails[0].Axis)
            && inputs.RegenAttempts < inputs.MaxRegenAttempts)
        {
            var axis = fails[0].Axis;
            return new SelfCertAggregateResult(
                SelfCertAxis.AggregateRegenAxis,
                RegenAxis: axis,
                CacheKeyHex: cacheKey,
                Reason: $"{Ns}|verdict={SelfCertAxis.AggregateRegenAxis}"
                      + $"|axis={axis}"
                      + $"|attempt={inputs.RegenAttempts + 1}/{inputs.MaxRegenAttempts}");
        }

        // Rule 2c — everything else → AggregateFail.
        var failAxesJoined = string.Join(",", fails.Select(v => v.Axis));
        var failReason = fails.Length > 1
            ? "multi-axis-fail"
            : (eligible.Contains(fails[0].Axis)
                ? "regen-attempts-exhausted"
                : "ineligible-axis-fail");
        return new SelfCertAggregateResult(
            SelfCertAxis.AggregateFail,
            RegenAxis: null,
            CacheKeyHex: cacheKey,
            Reason: $"{Ns}|verdict={SelfCertAxis.AggregateFail}"
                  + $"|reason={failReason}|failed=[{failAxesJoined}]");
    }
}

// ============================================================================
// AdversarialPolicyStressTester — Innovation 5.8d
// ============================================================================
// FOURTEENTH FUSION. The FRAGILITY AXIS — sweep one policy knob across a
// range and detect non-monotonic responses in a chosen output metric.
// "Bumping budget +10% selects 8 jobs; +20% selects 6 jobs" — that's a
// non-monotonic, fragile policy. Catches policy mis-calibration before it
// reaches production.
//
// Pure projection: composes 5.8c CounterFactualBudgetProjector across a
// linear sweep of one knob. Per-step monotonicity check on a chosen scalar
// output (selected job count, total cost, total savings).
//
// Stable companion to 5.8 (audit) and 5.8b (provenance) — together the
// three close the self-audit loop:
//   5.8   - is the OUTPUT consistent with itself?         (cross-axis check)
//   5.8b  - WHY did this job get this verdict?            (per-job DNA)
//   5.8d  - is the POLICY robust to small mutations?      (fragility check)
//
// Discipline:
//   §I-2 — pure projection.
//   §I-3 — math fully visible; NO clock anywhere.
//   §K rule #5 — additive, ≤700 prod LOC.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Which knob of ClusterAwareBudgetPolicy to sweep.</summary>
public enum StressKnob
{
    BudgetMs,
    PadCoefficient,
    DiscountPerSharedIngredient,
    JaccardThreshold,
}

/// <summary>Which scalar output to monitor for monotonicity.</summary>
public enum StressMetric
{
    SelectedJobCount,
    TotalEffectiveCostMs,
    TotalAmortisedSavingsMs,
    SelectedClusterCount,
}

/// <summary>One step in the sweep.</summary>
public sealed record StressStep(
    double KnobValue,
    double Multiplier,         // relative to baseline knob, 1.0 = baseline
    int SelectedJobCount,
    int SelectedClusterCount,
    long TotalEffectiveCostMs,
    long TotalAmortisedSavingsMs,
    double MetricValue);

/// <summary>Tunable knobs for 5.8d.</summary>
public sealed record StressTestPolicy(
    double SweepRange = 0.20,         // ±20% around baseline
    int StepCount = 5,                // odd number recommended (centred on baseline)
    bool RequireMonotonic = true)
{
    public static StressTestPolicy Default { get; } = new();

    public double SweepRange { get; init; } = SweepRange is > 0 and <= 1
        ? SweepRange
        : throw new ArgumentOutOfRangeException(nameof(SweepRange));

    public int StepCount { get; init; } = StepCount >= 3
        ? StepCount
        : throw new ArgumentOutOfRangeException(nameof(StepCount));
}

/// <summary>Final envelope.</summary>
public sealed record StressTestReport(
    StressKnob Knob,
    StressMetric Metric,
    bool IsMonotonic,
    bool IsStrictlyMonotonic,
    bool IsNonDecreasing,
    bool IsNonIncreasing,
    int InversionCount,
    double MaxStepDelta,
    IReadOnlyList<StressStep> Steps,
    string Reason,
    StressTestPolicy AppliedPolicy);

/// <summary>Pure projection. FOURTEENTH FUSION — fragility axis.</summary>
public static class AdversarialPolicyStressTester
{
    private const string Ns = "VL.cog.stress";

    public static StressTestReport Test(
        IEnumerable<ClusterAwareJobCandidate> candidates,
        BottleneckReport bottleneckReport,
        ClusterAwareBudgetPolicy basePolicy,
        StressKnob knob,
        StressMetric metric,
        StressTestPolicy? policy = null)
    {
        if (candidates is null) throw new ArgumentNullException(nameof(candidates));
        if (bottleneckReport is null) throw new ArgumentNullException(nameof(bottleneckReport));
        if (basePolicy is null) throw new ArgumentNullException(nameof(basePolicy));
        policy ??= StressTestPolicy.Default;

        var candList = candidates.Where(c => c is not null).ToList();

        // Build [1-range, …, 1, …, 1+range] with StepCount evenly-spaced points.
        var multipliers = new double[policy.StepCount];
        var lo = 1.0 - policy.SweepRange;
        var hi = 1.0 + policy.SweepRange;
        for (int i = 0; i < policy.StepCount; i++)
        {
            var t = policy.StepCount == 1 ? 0.5 : (double)i / (policy.StepCount - 1);
            multipliers[i] = lo + (hi - lo) * t;
        }

        var steps = new List<StressStep>(capacity: policy.StepCount);
        foreach (var mult in multipliers)
        {
            var mutated = MutateKnob(basePolicy, knob, mult);
            var plan = ClusterAwareBudgetPlanner.Plan(candList, bottleneckReport, mutated);

            double knobValue = knob switch
            {
                StressKnob.BudgetMs => mutated.BudgetMs,
                StressKnob.PadCoefficient => mutated.PadCoefficient,
                StressKnob.DiscountPerSharedIngredient => mutated.DiscountPerSharedIngredient,
                StressKnob.JaccardThreshold => mutated.JaccardThreshold,
                _ => 0.0,
            };

            int jobCount = plan.SelectedJobIds?.Count ?? 0;
            int clusterCount = plan.ClusterSelections.Count(c => c.Selected);
            double metricValue = metric switch
            {
                StressMetric.SelectedJobCount => jobCount,
                StressMetric.TotalEffectiveCostMs => plan.TotalEffectiveCostMs,
                StressMetric.TotalAmortisedSavingsMs => plan.TotalAmortisedSavingsMs,
                StressMetric.SelectedClusterCount => clusterCount,
                _ => 0.0,
            };

            steps.Add(new StressStep(
                KnobValue:                  knobValue,
                Multiplier:                 mult,
                SelectedJobCount:           jobCount,
                SelectedClusterCount:       clusterCount,
                TotalEffectiveCostMs:       plan.TotalEffectiveCostMs,
                TotalAmortisedSavingsMs:    plan.TotalAmortisedSavingsMs,
                MetricValue:                metricValue));
        }

        // Monotonicity classification.
        bool nonDecreasing = true, nonIncreasing = true;
        bool strictlyIncreasing = true, strictlyDecreasing = true;
        int inversions = 0;
        double maxStep = 0.0;
        for (int i = 1; i < steps.Count; i++)
        {
            var d = steps[i].MetricValue - steps[i - 1].MetricValue;
            if (d < 0) { nonDecreasing = false; strictlyIncreasing = false; }
            if (d > 0) { nonIncreasing = false; strictlyDecreasing = false; }
            if (d == 0) { strictlyIncreasing = false; strictlyDecreasing = false; }
            if (Math.Abs(d) > maxStep) maxStep = Math.Abs(d);
        }
        // Inversion = sign change in successive deltas (zig-zag).
        int? prevSign = null;
        for (int i = 1; i < steps.Count; i++)
        {
            var d = steps[i].MetricValue - steps[i - 1].MetricValue;
            int sign = d > 0 ? 1 : d < 0 ? -1 : 0;
            if (sign != 0 && prevSign.HasValue && prevSign.Value != 0 && sign != prevSign.Value)
                inversions++;
            if (sign != 0) prevSign = sign;
        }

        bool monotonic = nonDecreasing || nonIncreasing;
        bool strictlyMonotonic = strictlyIncreasing || strictlyDecreasing;

        var reason = $"{Ns}: knob={knob} metric={metric} steps={steps.Count} monotonic={monotonic} inversions={inversions} maxStep={maxStep:F2}";

        return new StressTestReport(
            Knob:                  knob,
            Metric:                metric,
            IsMonotonic:           monotonic,
            IsStrictlyMonotonic:   strictlyMonotonic,
            IsNonDecreasing:       nonDecreasing,
            IsNonIncreasing:       nonIncreasing,
            InversionCount:        inversions,
            MaxStepDelta:          maxStep,
            Steps:                 steps,
            Reason:                reason,
            AppliedPolicy:         policy);
    }

    private static ClusterAwareBudgetPolicy MutateKnob(
        ClusterAwareBudgetPolicy basePolicy, StressKnob knob, double multiplier)
    {
        return knob switch
        {
            StressKnob.BudgetMs => basePolicy with
            {
                BudgetMs = Math.Max(1L, (long)(basePolicy.BudgetMs * multiplier)),
            },
            StressKnob.PadCoefficient => basePolicy with
            {
                PadCoefficient = Math.Max(0.0, basePolicy.PadCoefficient * multiplier),
            },
            StressKnob.DiscountPerSharedIngredient => basePolicy with
            {
                DiscountPerSharedIngredient = Math.Max(0.0, basePolicy.DiscountPerSharedIngredient * multiplier),
            },
            StressKnob.JaccardThreshold => basePolicy with
            {
                JaccardThreshold = Math.Clamp(basePolicy.JaccardThreshold * multiplier, 0.0, 1.0),
            },
            _ => basePolicy,
        };
    }
}

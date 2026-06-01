// ============================================================================
// PolicyOscillationDetector — Innovation 5.9b
// ============================================================================
// TWENTY-FOURTH FUSION. The OSCILLATION axis. Reads PolicyLedgerReport
// (5.9a) and flags knobs whose direction reverses too often — the lab's
// recommender is fighting itself. Direction reversals on consecutive steps
// are the classic signal: up, down, up, down... A monotonic climb has 0
// reversals; a perfectly oscillating series has N-2.
//
// Pure: deterministic, no clock, no I/O.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PolicyOscillationFinding(
    string Knob,
    int ReversalCount,
    int StepCount,
    double ReversalRate,        // ReversalCount / max(1, StepCount-2)
    bool IsOscillating);

public sealed record PolicyOscillationPolicy(
    int MinStepsToConsider = 4,
    double OscillationThreshold = 0.5)   // reversal rate ≥ this → oscillating
{
    public static PolicyOscillationPolicy Default { get; } = new();

    public int MinStepsToConsider { get; init; } = MinStepsToConsider >= 2
        ? MinStepsToConsider
        : throw new ArgumentOutOfRangeException(nameof(MinStepsToConsider));

    public double OscillationThreshold { get; init; } =
        OscillationThreshold >= 0.0 && OscillationThreshold <= 1.0
            ? OscillationThreshold
            : throw new ArgumentOutOfRangeException(nameof(OscillationThreshold));
}

public sealed record PolicyOscillationReport(
    IReadOnlyList<PolicyOscillationFinding> Findings,
    int OscillatingKnobCount,
    string Reason,
    PolicyOscillationPolicy AppliedPolicy);

public static class PolicyOscillationDetector
{
    private const string Ns = "VL.cog.oscillation";

    public static PolicyOscillationReport Detect(
        PolicyLedgerReport ledger,
        PolicyOscillationPolicy? policy = null)
    {
        if (ledger is null) throw new ArgumentNullException(nameof(ledger));
        policy ??= PolicyOscillationPolicy.Default;

        var findings = new List<PolicyOscillationFinding>(ledger.KnobTraces.Count);
        int oscillating = 0;

        foreach (var trace in ledger.KnobTraces)
        {
            int n = trace.Steps.Count;
            int reversals = 0;
            int prevSign = 0; // -1, 0, +1

            for (int i = 1; i < n; i++)
            {
                var diff = trace.Steps[i].Value - trace.Steps[i - 1].Value;
                int sign = diff > 0 ? 1 : (diff < 0 ? -1 : 0);
                if (sign != 0 && prevSign != 0 && sign != prevSign) reversals++;
                if (sign != 0) prevSign = sign;
            }

            int comparable = Math.Max(1, n - 2);
            double rate = n >= 3 ? (double)reversals / comparable : 0.0;
            bool isOsc = n >= policy.MinStepsToConsider && rate >= policy.OscillationThreshold && reversals > 0;

            findings.Add(new PolicyOscillationFinding(
                Knob:          trace.Knob,
                ReversalCount: reversals,
                StepCount:     n,
                ReversalRate:  rate,
                IsOscillating: isOsc));

            if (isOsc) oscillating++;
        }

        return new PolicyOscillationReport(
            Findings:             findings,
            OscillatingKnobCount: oscillating,
            Reason:               $"{Ns} oscillating={oscillating}/{findings.Count}",
            AppliedPolicy:        policy);
    }
}

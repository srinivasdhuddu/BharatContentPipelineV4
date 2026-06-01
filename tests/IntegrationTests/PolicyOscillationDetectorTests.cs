using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PolicyOscillationDetectorTests
{
    private static PolicyMutationApplyReport Apply(ClusterAwareBudgetPolicy bef, ClusterAwareBudgetPolicy aft)
        => new(BasePolicy: bef, MutatedPolicy: aft,
            AppliedMutations: Array.Empty<AppliedMutation>(),
            AppliedCount: 0, SkippedCount: 0,
            Reason: "t", AppliedPolicy: PolicyMutationApplyPolicy.Default);

    private static PolicyLedgerReport BuildLedger(params long[] budgetMsSequence)
    {
        var reports = new System.Collections.Generic.List<PolicyMutationApplyReport>();
        for (int i = 1; i < budgetMsSequence.Length; i++)
        {
            var p0 = new ClusterAwareBudgetPolicy(BudgetMs: budgetMsSequence[i - 1]);
            var p1 = p0 with { BudgetMs = budgetMsSequence[i] };
            reports.Add(Apply(p0, p1));
        }
        return PolicyLedgerProjector.Project(reports);
    }

    [Fact]
    public void Null_ledger_throws()
        => Assert.Throws<ArgumentNullException>(() => PolicyOscillationDetector.Detect(null!));

    [Fact]
    public void Policy_validates()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyOscillationPolicy(MinStepsToConsider: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyOscillationPolicy(OscillationThreshold: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyOscillationPolicy(OscillationThreshold: 1.1));
    }

    [Fact]
    public void Monotonic_climb_has_zero_reversals()
    {
        var ledger = BuildLedger(100, 200, 300, 400, 500);
        var r = PolicyOscillationDetector.Detect(ledger);
        var f = r.Findings.Single(x => x.Knob == "BudgetMs");
        Assert.Equal(0, f.ReversalCount);
        Assert.False(f.IsOscillating);
    }

    [Fact]
    public void Perfectly_oscillating_series_is_flagged()
    {
        // up, down, up, down → 3 reversals over 5 points (steps n=5, comparable=3)
        var ledger = BuildLedger(100, 200, 100, 200, 100);
        var r = PolicyOscillationDetector.Detect(ledger);
        var f = r.Findings.Single(x => x.Knob == "BudgetMs");
        Assert.True(f.ReversalCount >= 2);
        Assert.True(f.IsOscillating);
        Assert.True(r.OscillatingKnobCount >= 1);
    }

    [Fact]
    public void Below_min_steps_never_oscillating()
    {
        var ledger = BuildLedger(100, 200, 100); // n=3, MinSteps default=4
        var r = PolicyOscillationDetector.Detect(ledger);
        Assert.All(r.Findings, f => Assert.False(f.IsOscillating));
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var ledger = BuildLedger(100, 200);
        var r = PolicyOscillationDetector.Detect(ledger);
        Assert.Same(PolicyOscillationPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var ledger = BuildLedger(100, 200);
        var r = PolicyOscillationDetector.Detect(ledger);
        Assert.Contains("VL.cog.oscillation", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var ledger = BuildLedger(100, 200, 100, 200, 100);
        var a = PolicyOscillationDetector.Detect(ledger);
        var b = PolicyOscillationDetector.Detect(ledger);
        Assert.Equal(a.OscillatingKnobCount, b.OscillatingKnobCount);
    }
}

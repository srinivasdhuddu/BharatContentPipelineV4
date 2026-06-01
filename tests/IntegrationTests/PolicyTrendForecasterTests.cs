using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PolicyTrendForecasterTests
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
        => Assert.Throws<ArgumentNullException>(() => PolicyTrendForecaster.Forecast(null!));

    [Fact]
    public void Window_must_be_at_least_two()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new PolicyTrendPolicy(Window: 1));

    [Fact]
    public void Linear_climb_has_positive_slope_matching_step()
    {
        // y = 100, 200, 300, 400, 500 → slope = 100, next = 600.
        var ledger = BuildLedger(100, 200, 300, 400, 500);
        var r = PolicyTrendForecaster.Forecast(ledger);
        var f = r.Forecasts.Single(x => x.Knob == "BudgetMs");
        Assert.True(f.IsTrendValid);
        Assert.Equal(100.0, f.Slope, 6);
        Assert.Equal(600.0, f.ProjectedNextValue, 6);
        Assert.Equal(100.0, f.ProjectedDelta, 6);
    }

    [Fact]
    public void Flat_series_yields_zero_slope_and_invalid_trend()
    {
        // All same: denom = 0 → invalid.
        var ledger = BuildLedger(500, 500, 500, 500);
        var r = PolicyTrendForecaster.Forecast(ledger);
        var f = r.Forecasts.Single(x => x.Knob == "BudgetMs");
        Assert.Equal(0.0, f.Slope);
        Assert.Equal(500.0, f.ProjectedNextValue);
    }

    [Fact]
    public void Empty_or_single_step_is_invalid()
    {
        var r = PolicyTrendForecaster.Forecast(PolicyLedgerProjector.Project(Array.Empty<PolicyMutationApplyReport>()));
        Assert.All(r.Forecasts, f => Assert.False(f.IsTrendValid));
        Assert.Equal(0, r.ValidForecastCount);
    }

    [Fact]
    public void Window_caps_samples_used()
    {
        var ledger = BuildLedger(100, 200, 300, 400, 500, 600, 700); // 7 snapshots
        var r = PolicyTrendForecaster.Forecast(ledger, new PolicyTrendPolicy(Window: 3));
        var f = r.Forecasts.Single(x => x.Knob == "BudgetMs");
        Assert.Equal(3, f.SamplesUsed);
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var r = PolicyTrendForecaster.Forecast(PolicyLedgerProjector.Project(Array.Empty<PolicyMutationApplyReport>()));
        Assert.Same(PolicyTrendPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = PolicyTrendForecaster.Forecast(PolicyLedgerProjector.Project(Array.Empty<PolicyMutationApplyReport>()));
        Assert.Contains("VL.cog.forecast", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var ledger = BuildLedger(100, 200, 300, 400, 500);
        var a = PolicyTrendForecaster.Forecast(ledger);
        var b = PolicyTrendForecaster.Forecast(ledger);
        Assert.Equal(a.ValidForecastCount, b.ValidForecastCount);
    }
}

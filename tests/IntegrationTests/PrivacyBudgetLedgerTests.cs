using System.Collections.Generic;
using SharedLibrary.Privacy;
using Xunit;

namespace IntegrationTests;

public class PrivacyBudgetLedgerTests
{
    [Fact]
    public void Charge_Within_Budget_Is_Granted_And_Tracks_Composition()
    {
        var l = new PrivacyBudgetLedger();
        l.RegisterScope("analytics:weekly", epsilonMax: 5.0, deltaMax: 1e-3);

        var c1 = l.Charge("analytics:weekly", 0.5, 1e-6);
        Assert.True(c1.Granted);
        Assert.False(c1.Frozen);
        Assert.True(c1.EpsilonSpent > 0);

        var c2 = l.Charge("analytics:weekly", 0.5, 1e-6);
        Assert.True(c2.Granted);
        Assert.True(c2.EpsilonSpent >= c1.EpsilonSpent);
    }

    [Fact]
    public void Exceeding_Budget_Freezes_Scope_And_Denies_Subsequent_Calls()
    {
        var l = new PrivacyBudgetLedger();
        l.RegisterScope("tight", epsilonMax: 0.6, deltaMax: 1e-3);

        // First charge fits.
        var c1 = l.Charge("tight", 0.5, 1e-6);
        Assert.True(c1.Granted);

        // Second charge of 0.5 would push composition over 0.6 -> freeze.
        var c2 = l.Charge("tight", 0.5, 1e-6);
        Assert.False(c2.Granted);
        Assert.True(c2.Frozen);

        // Subsequent attempts denied + remain frozen.
        var c3 = l.Charge("tight", 0.001, 1e-9);
        Assert.False(c3.Granted);
        Assert.True(c3.Frozen);
        Assert.Contains("frozen", c3.Reason);
    }

    [Fact]
    public void Snapshot_Reflects_Current_State()
    {
        var l = new PrivacyBudgetLedger();
        l.RegisterScope("s1", 5.0, 1e-3);
        l.Charge("s1", 0.4, 1e-6);
        l.Charge("s1", 0.4, 1e-6);
        var snap = l.Snapshot("s1");
        Assert.Equal(2, snap.ChargeCount);
        Assert.False(snap.Frozen);
        Assert.True(snap.EpsilonSpent > 0);
        Assert.Equal(5.0, snap.EpsilonMax);
    }

    [Fact]
    public void Unknown_Scope_Throws()
    {
        var l = new PrivacyBudgetLedger();
        Assert.Throws<System.InvalidOperationException>(() => l.Charge("missing", 0.1, 1e-6));
    }

    [Fact]
    public void Reason_Carries_VL_cog_privacy_Namespace()
    {
        var l = new PrivacyBudgetLedger();
        l.RegisterScope("ns-test", 5.0, 1e-3);
        var c = l.Charge("ns-test", 0.1, 1e-6);
        Assert.StartsWith("VL.cog.privacy.ledger", c.Reason);
    }

    [Fact]
    public void SnapshotAll_Returns_Sorted_By_ScopeId()
    {
        var l = new PrivacyBudgetLedger();
        l.RegisterScope("zeta", 5.0, 1e-3);
        l.RegisterScope("alpha", 5.0, 1e-3);
        l.RegisterScope("middle", 5.0, 1e-3);
        var all = l.SnapshotAll();
        Assert.Equal(3, all.Count);
        Assert.Equal("alpha", all[0].ScopeId);
        Assert.Equal("middle", all[1].ScopeId);
        Assert.Equal("zeta", all[2].ScopeId);
    }
}

public class PrivateInsightsServiceTests
{
    [Fact]
    public void Release_Within_Budget_Returns_Noisy_Value_With_Sigma()
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("ins", 5.0, 1e-3);
        var svc = new PrivateInsightsService(ledger);
        var r = svc.ReleaseCount("ins", "weekly-views", trueValue: 1234.0, l2Sensitivity: 1.0,
            epsilon: 0.5, delta: 1e-6, seed: 42);
        Assert.True(r.Released);
        Assert.True(r.Sigma > 0);
        Assert.False(double.IsNaN(r.NoisyValue));
        Assert.StartsWith("VL.cog.privacy.insight", r.Reason);
    }

    [Fact]
    public void Frozen_Scope_Returns_NotReleased_With_NaN_Value()
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("tiny", 0.6, 1e-3);
        var svc = new PrivateInsightsService(ledger);

        var r1 = svc.ReleaseCount("tiny", "a", 100, 1.0, 0.5, 1e-6, 1);
        Assert.True(r1.Released);

        // Push over budget.
        var r2 = svc.ReleaseCount("tiny", "b", 100, 1.0, 0.5, 1e-6, 2);
        Assert.False(r2.Released);
        Assert.True(double.IsNaN(r2.NoisyValue));
        Assert.True(r2.ScopeSnapshot.Frozen);
        Assert.Contains("frozen", r2.Reason);
    }

    [Fact]
    public void Batch_Release_Stops_Releasing_Once_Frozen()
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("batch", 0.7, 1e-3);
        var svc = new PrivateInsightsService(ledger);
        var insights = new List<(string, double)>
        {
            ("a", 10), ("b", 20), ("c", 30), ("d", 40), ("e", 50)
        };
        var results = svc.ReleaseBatch("batch", insights, l2Sensitivity: 1.0,
            epsilonPer: 0.5, deltaPer: 1e-6, seed: 100);
        Assert.Equal(5, results.Count);
        // First should be released, later ones frozen.
        Assert.True(results[0].Released);
        Assert.Contains(results, r => !r.Released);
        Assert.True(results[^1].ScopeSnapshot.Frozen);
    }

    [Fact]
    public void Sigma_Decreases_As_Epsilon_Increases()
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("s-low", 100.0, 1e-3);
        ledger.RegisterScope("s-high", 100.0, 1e-3);
        var svc = new PrivateInsightsService(ledger);
        var lo = svc.ReleaseCount("s-low", "x", 100, 1.0, 0.1, 1e-6, 1);
        var hi = svc.ReleaseCount("s-high", "x", 100, 1.0, 5.0, 1e-6, 1);
        Assert.True(lo.Sigma > hi.Sigma);
    }
}

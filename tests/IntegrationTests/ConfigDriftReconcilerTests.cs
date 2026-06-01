using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConfigDriftReconcilerTests
{
    [Fact]
    public void Reconcile_NullBaseline_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ConfigDriftReconciler.Reconcile(null!, new Dictionary<string, string>()));

    [Fact]
    public void Reconcile_NullLive_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ConfigDriftReconciler.Reconcile(new Dictionary<string, string>(), null!));

    [Fact]
    public void Reconcile_Empty_NoDrift()
    {
        var report = ConfigDriftReconciler.Reconcile(new Dictionary<string, string>(), new Dictionary<string, string>());
        Assert.Equal(0, report.AddedCount);
        Assert.Equal(0, report.RemovedCount);
        Assert.Equal(0, report.ChangedCount);
        Assert.Contains("VL.cog.configdrift", report.Reason);
    }

    [Fact]
    public void Reconcile_AddedKey()
    {
        var baseline = new Dictionary<string, string>();
        var live = new Dictionary<string, string> { ["x"] = "1" };
        var report = ConfigDriftReconciler.Reconcile(baseline, live);
        Assert.Equal(1, report.AddedCount);
        Assert.Equal("added", report.Diffs[0].Kind);
        Assert.Equal("high", report.Diffs[0].Severity);
    }

    [Fact]
    public void Reconcile_RemovedKey()
    {
        var baseline = new Dictionary<string, string> { ["x"] = "1" };
        var live = new Dictionary<string, string>();
        var report = ConfigDriftReconciler.Reconcile(baseline, live);
        Assert.Equal(1, report.RemovedCount);
        Assert.Equal("removed", report.Diffs[0].Kind);
    }

    [Fact]
    public void Reconcile_ChangedValue_Medium()
    {
        var baseline = new Dictionary<string, string> { ["x"] = "1" };
        var live = new Dictionary<string, string> { ["x"] = "2" };
        var report = ConfigDriftReconciler.Reconcile(baseline, live);
        Assert.Equal(1, report.ChangedCount);
        Assert.Equal("medium", report.Diffs[0].Severity);
    }

    [Fact]
    public void Reconcile_IdenticalValues_NoDrift()
    {
        var baseline = new Dictionary<string, string> { ["x"] = "1" };
        var live = new Dictionary<string, string> { ["x"] = "1" };
        var report = ConfigDriftReconciler.Reconcile(baseline, live);
        Assert.Empty(report.Diffs);
    }

    [Fact]
    public void Reconcile_HighSeverityFirst()
    {
        var baseline = new Dictionary<string, string> { ["k1"] = "v1", ["k2"] = "v2" };
        var live = new Dictionary<string, string> { ["k1"] = "vX", ["k3"] = "v3" }; // k1 changed, k2 removed, k3 added
        var report = ConfigDriftReconciler.Reconcile(baseline, live);
        Assert.Equal("high", report.Diffs[0].Severity);
    }

    [Fact]
    public void Reconcile_DriftRatioComputed()
    {
        var baseline = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2", ["c"] = "3", ["d"] = "4" };
        var live = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2", ["c"] = "3", ["d"] = "X" };
        var report = ConfigDriftReconciler.Reconcile(baseline, live);
        Assert.Equal(0.25, report.DriftRatio, 5);
    }

    [Fact]
    public void Reconcile_EntryCarriesValues()
    {
        var baseline = new Dictionary<string, string> { ["x"] = "1" };
        var live = new Dictionary<string, string> { ["x"] = "2" };
        var report = ConfigDriftReconciler.Reconcile(baseline, live);
        Assert.Equal("1", report.Diffs[0].BaselineValue);
        Assert.Equal("2", report.Diffs[0].LiveValue);
    }
}

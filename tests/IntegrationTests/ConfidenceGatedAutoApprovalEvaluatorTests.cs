using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.7c — Confidence-Gated Auto-Approval Evaluator locked properties.
/// Pure planner; no DI, no I/O, no DB. Closes parked 4.6 audit gap.
/// </summary>
public class ConfidenceGatedAutoApprovalEvaluatorTests
{
    private static readonly DateTimeOffset Anchor = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static QualityScorePrediction MakePrediction(double score, double confidence) =>
        new(
            ExpectedScore: score,
            Band: score < 0.4 ? QualityBand.Poor
                : score < 0.65 ? QualityBand.Acceptable
                : score < 0.85 ? QualityBand.Good
                : QualityBand.Excellent,
            Confidence: confidence,
            Components: Array.Empty<QualityComponent>(),
            HistoricalSampleCount: 0,
            AppliedPolicy: QualityScorePolicy.Default);

    private static IReadOnlyList<OperatorApprovalSample> History(
        int approvedCount, int rejectedCount, string intentId = "ApolloKidsCartoon",
        DateTimeOffset? offsetFrom = null)
    {
        var anchor = offsetFrom ?? Anchor;
        var list = new List<OperatorApprovalSample>(approvedCount + rejectedCount);
        for (int i = 0; i < approvedCount; i++)
            list.Add(new OperatorApprovalSample(intentId, true, anchor.AddHours(-1 - i)));
        for (int j = 0; j < rejectedCount; j++)
            list.Add(new OperatorApprovalSample(intentId, false, anchor.AddHours(-1 - approvedCount - j)));
        return list;
    }

    [Fact]
    public void AllThreeGates_pass_returns_AutoApprove()
    {
        var pred = MakePrediction(0.90, 0.90);
        var hist = History(approvedCount: 38, rejectedCount: 1); // ~0.97
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(AutoApprovalDecision.AutoApprove, report.Decision);
        Assert.True(report.ScoreGatePassed);
        Assert.True(report.ConfidenceGatePassed);
        Assert.True(report.HistoricalGatePassed);
        Assert.Empty(report.FailedGates);
        Assert.Equal(39, report.HistoricalSampleCount);
        Assert.Contains("all gates pass", report.Reason);
    }

    [Fact]
    public void Score_below_threshold_routes_to_ManualReview()
    {
        var pred = MakePrediction(0.70, 0.90);
        var hist = History(approvedCount: 38, rejectedCount: 1);
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(AutoApprovalDecision.ManualReview, report.Decision);
        Assert.False(report.ScoreGatePassed);
        Assert.True(report.ConfidenceGatePassed);
        Assert.True(report.HistoricalGatePassed);
        Assert.Single(report.FailedGates);
        Assert.Contains("score=0.70", report.FailedGates[0]);
    }

    [Fact]
    public void Confidence_below_threshold_routes_to_ManualReview()
    {
        var pred = MakePrediction(0.90, 0.50);
        var hist = History(38, 1);
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(AutoApprovalDecision.ManualReview, report.Decision);
        Assert.False(report.ConfidenceGatePassed);
        Assert.Single(report.FailedGates);
        Assert.Contains("confidence=0.50", report.FailedGates[0]);
    }

    [Fact]
    public void History_below_min_samples_routes_to_ManualReview_with_history_thin_reason()
    {
        var pred = MakePrediction(0.90, 0.90);
        var hist = History(5, 0); // 100% but too few
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(AutoApprovalDecision.ManualReview, report.Decision);
        Assert.False(report.HistoricalGatePassed);
        Assert.Contains("history-thin", report.FailedGates.Single());
    }

    [Fact]
    public void History_below_approval_rate_routes_to_ManualReview()
    {
        var pred = MakePrediction(0.90, 0.90);
        var hist = History(28, 12); // 40 samples, 70% approval
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(AutoApprovalDecision.ManualReview, report.Decision);
        Assert.False(report.HistoricalGatePassed);
        Assert.Contains("approval-rate=0.70", report.FailedGates.Single());
    }

    [Fact]
    public void All_three_gates_fail_yields_three_FailedGates_entries()
    {
        var pred = MakePrediction(0.50, 0.40);
        var hist = History(2, 0);
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(AutoApprovalDecision.ManualReview, report.Decision);
        Assert.Equal(3, report.FailedGates.Count);
        // Order: score, confidence, history.
        Assert.StartsWith("score=", report.FailedGates[0]);
        Assert.StartsWith("confidence=", report.FailedGates[1]);
        Assert.Contains("history-thin", report.FailedGates[2]);
    }

    [Fact]
    public void Empty_history_with_default_policy_fails_history_gate()
    {
        var pred = MakePrediction(0.90, 0.90);
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, history: null, Anchor);

        Assert.Equal(AutoApprovalDecision.ManualReview, report.Decision);
        Assert.Equal(0, report.HistoricalSampleCount);
        Assert.Equal(0.0, report.HistoricalApprovalRate);
        Assert.False(report.HistoricalGatePassed);
    }

    [Fact]
    public void Stale_samples_outside_lookback_are_filtered_out()
    {
        var pred = MakePrediction(0.90, 0.90);
        // Default lookback 60 days; place 35 approvals at -90 days and 5 at -1 day.
        var stale = Enumerable.Range(0, 35)
            .Select(i => new OperatorApprovalSample("ApolloKidsCartoon", true, Anchor.AddDays(-90 - i)));
        var fresh = Enumerable.Range(0, 5)
            .Select(i => new OperatorApprovalSample("ApolloKidsCartoon", true, Anchor.AddDays(-1 - i)));
        var hist = stale.Concat(fresh).ToArray();

        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(5, report.HistoricalSampleCount);
        Assert.False(report.HistoricalGatePassed); // 5 < default 30 minimum
    }

    [Fact]
    public void Future_dated_samples_are_filtered_out_as_clock_skew()
    {
        var pred = MakePrediction(0.90, 0.90);
        var future = new OperatorApprovalSample("ApolloKidsCartoon", true, Anchor.AddDays(+5));
        var hist = History(38, 1).Concat(new[] { future }).ToArray();

        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(39, report.HistoricalSampleCount);
        Assert.Equal(AutoApprovalDecision.AutoApprove, report.Decision);
    }

    [Fact]
    public void Custom_policy_can_relax_thresholds_to_admit_marginal_jobs()
    {
        var pred = MakePrediction(0.65, 0.65);
        var hist = History(8, 2); // 80% over 10 samples
        var policy = new AutoApprovalPolicy(
            MinExpectedScore: 0.60,
            MinConfidence: 0.60,
            MinHistoricalApprovalRate: 0.75,
            MinHistoricalSamples: 5);

        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor, policy);

        Assert.Equal(AutoApprovalDecision.AutoApprove, report.Decision);
        Assert.Same(policy, report.AppliedPolicy);
    }

    [Fact]
    public void Custom_policy_can_tighten_thresholds_to_force_review()
    {
        var pred = MakePrediction(0.85, 0.85);
        var hist = History(38, 1);
        var policy = new AutoApprovalPolicy(MinExpectedScore: 0.95);

        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor, policy);

        Assert.Equal(AutoApprovalDecision.ManualReview, report.Decision);
        Assert.Single(report.FailedGates);
    }

    [Fact]
    public void ApprovalRate_is_exact_for_known_history()
    {
        var pred = MakePrediction(0.90, 0.90);
        var hist = History(95, 5); // exactly 0.95
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(0.95, report.HistoricalApprovalRate, 9);
        Assert.Equal(100, report.HistoricalSampleCount);
        Assert.Equal(AutoApprovalDecision.AutoApprove, report.Decision);
    }

    [Fact]
    public void Boundary_minimum_approval_rate_passes_at_exact_threshold()
    {
        var pred = MakePrediction(0.90, 0.90);
        var hist = History(76, 4); // 0.95 over 80 — exactly at default threshold
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.True(report.HistoricalGatePassed);
        Assert.Equal(AutoApprovalDecision.AutoApprove, report.Decision);
    }

    [Fact]
    public void Determinism_same_input_yields_identical_report()
    {
        var pred = MakePrediction(0.90, 0.90);
        var hist = History(38, 1);

        var r1 = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);
        var r2 = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);

        Assert.Equal(r1.Decision, r2.Decision);
        Assert.Equal(r1.ExpectedScore, r2.ExpectedScore);
        Assert.Equal(r1.HistoricalApprovalRate, r2.HistoricalApprovalRate);
        Assert.Equal(r1.HistoricalSampleCount, r2.HistoricalSampleCount);
        Assert.Equal(r1.Reason, r2.Reason);
    }

    [Fact]
    public void Order_of_history_does_not_affect_outcome()
    {
        var pred = MakePrediction(0.90, 0.90);
        var hist = History(38, 1).ToArray();
        var reordered = hist.Reverse().ToArray();

        var r1 = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);
        var r2 = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, reordered, Anchor);

        Assert.Equal(r1.Decision, r2.Decision);
        Assert.Equal(r1.HistoricalApprovalRate, r2.HistoricalApprovalRate, 9);
    }

    [Fact]
    public void AppliedPolicy_is_echoed_unchanged_on_default_path()
    {
        var pred = MakePrediction(0.50, 0.50);
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, history: null, Anchor);

        Assert.Same(AutoApprovalPolicy.Default, report.AppliedPolicy);
    }

    [Fact]
    public void Null_prediction_throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ConfidenceGatedAutoApprovalEvaluator.Evaluate(null!, null, Anchor));
    }

    [Fact]
    public void Policy_validates_thresholds_outside_unit_interval()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutoApprovalPolicy(MinExpectedScore: 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutoApprovalPolicy(MinExpectedScore: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutoApprovalPolicy(MinConfidence: 2.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutoApprovalPolicy(MinHistoricalApprovalRate: -0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutoApprovalPolicy(MinHistoricalSamples: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutoApprovalPolicy(HistoricalLookback: TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutoApprovalPolicy(HistoricalLookback: TimeSpan.FromDays(-1)));
    }

    [Fact]
    public void OperatorApprovalSample_validates_intent_id_required()
    {
        Assert.Throws<ArgumentException>(() => new OperatorApprovalSample("", true, Anchor));
        Assert.Throws<ArgumentException>(() => new OperatorApprovalSample("   ", true, Anchor));
        Assert.Throws<ArgumentException>(() => new OperatorApprovalSample(null!, true, Anchor));
    }

    [Fact]
    public void Null_entries_in_history_are_silently_dropped()
    {
        var pred = MakePrediction(0.90, 0.90);
        var hist = new[] {
            new OperatorApprovalSample("X", true, Anchor.AddDays(-1)),
            null!,
            new OperatorApprovalSample("X", true, Anchor.AddDays(-2))
        };
        var report = ConfidenceGatedAutoApprovalEvaluator.Evaluate(pred, hist, Anchor);
        Assert.Equal(2, report.HistoricalSampleCount);
    }

    [Fact]
    public void Namespace_lint_all_exported_types_under_VideoLab()
    {
        Type[] exported =
        {
            typeof(ConfidenceGatedAutoApprovalEvaluator),
            typeof(OperatorApprovalSample),
            typeof(AutoApprovalDecision),
            typeof(AutoApprovalPolicy),
            typeof(AutoApprovalReport),
        };
        foreach (var t in exported)
            Assert.Equal("SharedLibrary.Intelligence.VideoLab", t.Namespace);
    }
}

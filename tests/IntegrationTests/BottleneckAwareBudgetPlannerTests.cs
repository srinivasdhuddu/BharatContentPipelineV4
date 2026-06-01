using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.4e: bottleneck-aware budget planner — fusion of 5.4 + 5.2.</summary>
public class BottleneckAwareBudgetPlannerTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static Guid J(int n) =>
        Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static StageTimingSample T(string stage, long ms, double hoursAgo = 1.0) =>
        new(Guid.NewGuid(), stage, ms, Now.AddHours(-hoursAgo));

    private static BottleneckAwareJobCandidate Cand(
        int idx, long baseMs, double priority, string stage,
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic,
        RenderMode mode = RenderMode.Parallax2_5D) =>
        new(J(idx), baseMs, priority, stage, intent, mode);

    private static BottleneckReport ReportFor(params (string stage, long[] durations)[] stages)
    {
        var samples = stages
            .SelectMany(s => s.durations.Select(d => T(s.stage, d)))
            .ToList();
        return PipelineBottleneckDetector.Detect(samples, Now);
    }

    private static BottleneckReport EmptyReport() =>
        BottleneckReport.Empty(Now.AddHours(-24), Now, "test-empty");

    // ─── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_candidates_yields_empty_inner_plan()
    {
        var plan = BottleneckAwareBudgetPlanner.Plan(
            Array.Empty<BottleneckAwareJobCandidate>(), EmptyReport());

        plan.BasePlan.JobsSelected.Should().Be(0);
        plan.PadDecisions.Should().BeEmpty();
        plan.TotalBaseDurationMs.Should().Be(0);
        plan.TotalPaddedDurationMs.Should().Be(0);
        plan.TotalSafetyMarginMs.Should().Be(0);
    }

    // ─── Identity property: α = 0 reduces 5.4e to 5.2 ──────────────────

    [Fact]
    public void Zero_pad_coefficient_is_identity_to_pure_5_2()
    {
        // Build a known-flaky stage report (high P95/Mean)
        var report = ReportFor(("render", new long[] { 100, 100, 100, 100, 9999 }));

        var cands = new[]
        {
            Cand(1, 60_000,  0.9, "render"),
            Cand(2, 90_000,  0.7, "render"),
            Cand(3, 120_000, 0.5, "render"),
        };

        var planNoPad = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                BudgetMs: TimeSpan.FromMinutes(10).Ticks / TimeSpan.TicksPerMillisecond,
                PadCoefficient: 0.0));

        planNoPad.PadDecisions.Should().AllSatisfy(d =>
            d.AppliedMultiplier.Should().Be(1.0));
        planNoPad.PadDecisions.Should().AllSatisfy(d =>
            d.PaddedEstimatedDurationMs.Should().Be(d.BaseEstimatedDurationMs));
        planNoPad.TotalSafetyMarginMs.Should().Be(0);
    }

    // ─── Pad applied when P95 > Mean ───────────────────────────────────

    [Fact]
    public void Stage_with_high_tail_gets_padded()
    {
        // render: durations [1000]×4 + [3000] → mean=1400, P95=3000, ratio≈2.14
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 3000 }));

        var cands = new[] { Cand(1, 60_000, 0.9, "render") };

        var plan = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                BudgetMs: TimeSpan.FromMinutes(60).Ticks / TimeSpan.TicksPerMillisecond,
                PadCoefficient: 0.5));

        var d = plan.PadDecisions.Single();
        d.AppliedMultiplier.Should().BeGreaterThan(1.0);
        d.PaddedEstimatedDurationMs.Should().BeGreaterThan(d.BaseEstimatedDurationMs);
        plan.TotalSafetyMarginMs.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Pad_formula_exact_for_known_distribution()
    {
        // Pick numbers so the formula is hand-verifiable.
        // render: [100, 100, 100, 100, 200] (n=5) → mean=120, sorted[4]=200, P95=200
        // ratio = 200/120 = 1.6667
        // α = 0.5 → nudge = 0.5 × (1.6667 - 1) = 0.3333
        // multiplier = 1 + 0.3333 = 1.3333
        var report = ReportFor(("render", new long[] { 100, 100, 100, 100, 200 }));

        var cands = new[] { Cand(1, 60_000, 1.0, "render") };

        var plan = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                BudgetMs: TimeSpan.FromHours(2).Ticks / TimeSpan.TicksPerMillisecond,
                PadCoefficient: 0.5,
                MaxPadMultiplier: 5.0));

        var d = plan.PadDecisions.Single();
        d.AppliedMultiplier.Should().BeApproximately(1.0 + 0.5 * (200.0 / 120.0 - 1.0), 1e-9);
        // Padded = ceil(60_000 × 1.3333…) = ceil(80_000) = 80_000
        d.PaddedEstimatedDurationMs.Should().Be((long)Math.Ceiling(60_000 * d.AppliedMultiplier));
    }

    // ─── No pad when P95 ≤ Mean ────────────────────────────────────────

    [Fact]
    public void No_tail_distribution_yields_no_pad()
    {
        // All identical → P95 = Mean → ratio = 1 → nudge = 0 → multiplier = 1
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 1000 }));

        var cands = new[] { Cand(1, 60_000, 1.0, "render") };

        var plan = BottleneckAwareBudgetPlanner.Plan(cands, report);

        plan.PadDecisions[0].AppliedMultiplier.Should().Be(1.0);
        plan.PadDecisions[0].PaddedEstimatedDurationMs.Should().Be(60_000);
    }

    // ─── MaxPadMultiplier cap ──────────────────────────────────────────

    [Fact]
    public void Multiplier_capped_at_MaxPadMultiplier()
    {
        // Extreme tail: ratio = 100/1 → unchecked α=10 × 99 = 990 → must cap.
        var report = ReportFor(("render", new long[] { 1, 1, 1, 1, 100 }));

        var cands = new[] { Cand(1, 1000, 1.0, "render") };

        var plan = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                BudgetMs: TimeSpan.FromHours(2).Ticks / TimeSpan.TicksPerMillisecond,
                PadCoefficient: 10.0,
                MaxPadMultiplier: 3.0));

        plan.PadDecisions[0].AppliedMultiplier.Should().Be(3.0);
        plan.PadDecisions[0].PaddedEstimatedDurationMs.Should().Be(3000);
    }

    // ─── No-stats fallback ─────────────────────────────────────────────

    [Fact]
    public void Stage_missing_from_report_uses_fallback_multiplier()
    {
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 1000 }));

        var cands = new[] { Cand(1, 60_000, 1.0, "voice_synth") }; // not in report

        var plan = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                NoStatsFallbackMultiplier: 1.5,
                MaxPadMultiplier: 3.0));

        plan.PadDecisions[0].AppliedMultiplier.Should().Be(1.5);
        plan.PadDecisions[0].PaddedEstimatedDurationMs.Should().Be(90_000);
        plan.PadDecisions[0].Reason.Should().Contain("no statistics");
    }

    [Fact]
    public void Empty_PrimaryStage_uses_fallback_multiplier()
    {
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 1000 }));

        var cands = new[] { Cand(1, 60_000, 1.0, "") };

        var plan = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(NoStatsFallbackMultiplier: 1.0));

        plan.PadDecisions[0].AppliedMultiplier.Should().Be(1.0);
        plan.PadDecisions[0].Reason.Should().Contain("No PrimaryStage");
    }

    // ─── Padding never shrinks ─────────────────────────────────────────

    [Fact]
    public void Padded_duration_never_below_base()
    {
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 1000 }));

        var cands = new[]
        {
            Cand(1, 60_000, 1.0, "render"),
            Cand(2, 30_000, 0.5, "voice_synth"), // no stats → fallback
        };

        var plan = BottleneckAwareBudgetPlanner.Plan(cands, report);

        plan.PadDecisions.Should().AllSatisfy(d =>
            d.PaddedEstimatedDurationMs.Should().BeGreaterOrEqualTo(d.BaseEstimatedDurationMs));
    }

    // ─── Inner 5.2 plan never overruns budget ──────────────────────────

    [Fact]
    public void Inner_plan_never_overruns_budget()
    {
        // High-tail render stage forces big pads. With a tight budget the
        // padded knapsack must still fit — proving inheritance of 5.2's never-overrun.
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 5000 }));

        var rng = new Random(99);
        var cands = Enumerable.Range(1, 30)
            .Select(i => Cand(i, rng.Next(60_000, 600_000), rng.NextDouble(), "render"))
            .ToArray();

        var plan = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                BudgetMs: TimeSpan.FromHours(4).Ticks / TimeSpan.TicksPerMillisecond,
                PadCoefficient: 1.0));

        plan.BasePlan.TotalEstimatedDurationMs
            .Should().BeLessOrEqualTo(plan.BasePlan.BudgetMs);
    }

    // ─── Tail-aware planning picks differently than naive ──────────────

    [Fact]
    public void High_tail_pads_can_evict_marginal_jobs_that_naive_plan_would_keep()
    {
        // Stage "render" has high tail (P95/Mean ~ 5).
        // Two jobs at base 60min each, priority 0.6 + 0.5. Budget 130min.
        // Naive (α=0): both fit (120min ≤ 130min). Both selected.
        // Padded (α=0.5, ratio=5 → multiplier=3 capped): each becomes 180min. Neither fits alone in 130min.
        // → Naive selects 2, padded selects 0 (or fewer).
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 5000 }));

        var cands = new[]
        {
            Cand(1, 60L * 60_000, 0.6, "render"),
            Cand(2, 60L * 60_000, 0.5, "render"),
        };

        var planNaive = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                BudgetMs: 130L * 60_000,
                PadCoefficient: 0.0));

        var planPadded = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                BudgetMs: 130L * 60_000,
                PadCoefficient: 0.5,
                MaxPadMultiplier: 5.0));

        planNaive.BasePlan.JobsSelected.Should().Be(2);
        planPadded.BasePlan.JobsSelected.Should().BeLessThan(planNaive.BasePlan.JobsSelected);
    }

    // ─── Mixed-stage plan ──────────────────────────────────────────────

    [Fact]
    public void Mixed_stage_jobs_get_per_stage_pads()
    {
        // render: high tail (ratio ~ 5)
        // voice_synth: no tail (ratio = 1)
        var report = ReportFor(
            ("render",      new long[] { 1000, 1000, 1000, 1000, 5000 }),
            ("voice_synth", new long[] { 500,  500,  500,  500,  500  }));

        var cands = new[]
        {
            Cand(1, 60_000, 1.0, "render"),
            Cand(2, 60_000, 1.0, "voice_synth"),
        };

        var plan = BottleneckAwareBudgetPlanner.Plan(
            cands, report,
            new BottleneckAwareBudgetPolicy(
                BudgetMs: TimeSpan.FromHours(4).Ticks / TimeSpan.TicksPerMillisecond,
                PadCoefficient: 0.5,
                MaxPadMultiplier: 5.0));

        var renderDecision = plan.PadDecisions.Single(d => d.Stage == "render");
        var voiceDecision  = plan.PadDecisions.Single(d => d.Stage == "voice_synth");

        renderDecision.AppliedMultiplier.Should().BeGreaterThan(1.0);
        voiceDecision.AppliedMultiplier.Should().Be(1.0);
    }

    // ─── Diagnostic envelope ───────────────────────────────────────────

    [Fact]
    public void TotalSafetyMargin_equals_padded_minus_base()
    {
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 3000 }));

        var cands = new[]
        {
            Cand(1, 60_000, 1.0, "render"),
            Cand(2, 30_000, 1.0, "render"),
            Cand(3, 90_000, 1.0, "render"),
        };

        var plan = BottleneckAwareBudgetPlanner.Plan(cands, report);

        plan.TotalSafetyMarginMs
            .Should().Be(plan.TotalPaddedDurationMs - plan.TotalBaseDurationMs);
    }

    [Fact]
    public void All_candidates_get_a_pad_decision_row()
    {
        var report = ReportFor(("render", new long[] { 1000, 1000, 1000, 1000, 3000 }));

        var cands = Enumerable.Range(1, 7)
            .Select(i => Cand(i, 60_000, 0.5, "render"))
            .ToArray();

        var plan = BottleneckAwareBudgetPlanner.Plan(cands, report);

        plan.PadDecisions.Should().HaveCount(7);
        plan.PadDecisions.Select(d => d.JobId)
            .Should().BeEquivalentTo(cands.Select(c => c.JobId));
    }

    // ─── Purity ────────────────────────────────────────────────────────

    [Fact]
    public void Two_runs_with_same_inputs_produce_equal_plans()
    {
        var report = ReportFor(
            ("render",      new long[] { 1000, 1000, 1000, 1000, 4000 }),
            ("voice_synth", new long[] { 500,  600,  700,  800,  900  }));

        var rng = new Random(31);
        var cands = Enumerable.Range(1, 20)
            .Select(i => Cand(i, rng.Next(30_000, 300_000), rng.NextDouble(),
                rng.Next(2) == 0 ? "render" : "voice_synth"))
            .ToArray();

        var plan1 = BottleneckAwareBudgetPlanner.Plan(cands, report);
        var plan2 = BottleneckAwareBudgetPlanner.Plan(cands, report);

        plan1.BasePlan.JobsSelected.Should().Be(plan2.BasePlan.JobsSelected);
        plan1.BasePlan.SelectedJobIds.Should().Equal(plan2.BasePlan.SelectedJobIds);
        plan1.PadDecisions.Select(d => (d.JobId, d.AppliedMultiplier, d.PaddedEstimatedDurationMs))
            .Should().Equal(plan2.PadDecisions.Select(d =>
                (d.JobId, d.AppliedMultiplier, d.PaddedEstimatedDurationMs)));
        plan1.TotalSafetyMarginMs.Should().Be(plan2.TotalSafetyMarginMs);
    }

    // ─── Empty report passthrough ──────────────────────────────────────

    [Fact]
    public void Empty_report_falls_back_for_every_candidate()
    {
        var cands = new[]
        {
            Cand(1, 60_000, 1.0, "render"),
            Cand(2, 30_000, 1.0, "voice_synth"),
        };

        var plan = BottleneckAwareBudgetPlanner.Plan(
            cands, EmptyReport(),
            new BottleneckAwareBudgetPolicy(NoStatsFallbackMultiplier: 1.2));

        plan.PadDecisions.Should().AllSatisfy(d =>
            d.AppliedMultiplier.Should().Be(1.2));
    }

    // ─── Input guards ──────────────────────────────────────────────────

    [Fact]
    public void Null_candidates_throws()
    {
        var act = () => BottleneckAwareBudgetPlanner.Plan(null!, EmptyReport());
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Null_report_throws()
    {
        var act = () => BottleneckAwareBudgetPlanner.Plan(
            Array.Empty<BottleneckAwareJobCandidate>(), null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Zero_or_negative_BudgetMs_throws()
    {
        var act = () => BottleneckAwareBudgetPlanner.Plan(
            Array.Empty<BottleneckAwareJobCandidate>(), EmptyReport(),
            new BottleneckAwareBudgetPolicy(BudgetMs: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Negative_PadCoefficient_throws()
    {
        var act = () => BottleneckAwareBudgetPlanner.Plan(
            Array.Empty<BottleneckAwareJobCandidate>(), EmptyReport(),
            new BottleneckAwareBudgetPolicy(PadCoefficient: -0.1));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MaxPadMultiplier_below_one_throws()
    {
        var act = () => BottleneckAwareBudgetPlanner.Plan(
            Array.Empty<BottleneckAwareJobCandidate>(), EmptyReport(),
            new BottleneckAwareBudgetPolicy(MaxPadMultiplier: 0.5));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void NoStatsFallback_below_one_throws()
    {
        var act = () => BottleneckAwareBudgetPlanner.Plan(
            Array.Empty<BottleneckAwareJobCandidate>(), EmptyReport(),
            new BottleneckAwareBudgetPolicy(NoStatsFallbackMultiplier: 0.5));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void NoStatsFallback_above_MaxPadMultiplier_throws()
    {
        var act = () => BottleneckAwareBudgetPlanner.Plan(
            Array.Empty<BottleneckAwareJobCandidate>(), EmptyReport(),
            new BottleneckAwareBudgetPolicy(
                NoStatsFallbackMultiplier: 4.0, MaxPadMultiplier: 3.0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── Namespace lint ────────────────────────────────────────────────

    [Fact]
    public void Types_live_in_VideoLab_namespace()
    {
        typeof(BottleneckAwareBudgetPlanner).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(BottleneckAwareJobCandidate).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(StagePadDecision).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(BottleneckAwareBudgetPolicy).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(BottleneckAwareBudgetPlan).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}

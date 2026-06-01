using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.2: render budget planner — pure 0/1 knapsack with greedy fallback.</summary>
public class RenderBudgetPlannerTests
{
    private static RenderJobCandidate Job(string idHex, int durationMin, double priority,
        UserRenderIntent intent = UserRenderIntent.NewsExplainer,
        RenderMode mode = RenderMode.Slideshow)
        => new(
            JobId:               Guid.Parse($"00000000-0000-0000-0000-{idHex.PadLeft(12, '0')}"),
            EstimatedDurationMs: durationMin * 60_000L,
            PriorityScore:       priority,
            Intent:              intent,
            Mode:                mode);

    // ─── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_input_yields_empty_plan()
    {
        var r = RenderBudgetPlanner.Plan(Array.Empty<RenderJobCandidate>());

        r.CandidatesConsidered.Should().Be(0);
        r.JobsSelected.Should().Be(0);
        r.SelectedJobIds.Should().BeEmpty();
        r.TotalEstimatedDurationMs.Should().Be(0);
        r.RemainingBudgetMs.Should().Be(r.BudgetMs);
        r.TotalPriorityScore.Should().Be(0);
        r.Algorithm.Should().Be("None");
    }

    // ─── Trivial single-job cases ──────────────────────────────────────

    [Fact]
    public void Single_fitting_job_is_selected()
    {
        var r = RenderBudgetPlanner.Plan(new[] { Job("1", 30, 0.5) });

        r.JobsSelected.Should().Be(1);
        r.SelectedJobIds.Should().HaveCount(1);
        r.TotalEstimatedDurationMs.Should().Be(30 * 60_000L);
        r.RemainingBudgetMs.Should().Be((4 * 60 - 30) * 60_000L);
        r.Algorithm.Should().Be("DP");
    }

    [Fact]
    public void Single_oversized_job_yields_empty_plan()
    {
        // 5h job vs default 4h budget
        var r = RenderBudgetPlanner.Plan(new[] { Job("1", 300, 1.0) });

        r.JobsSelected.Should().Be(0);
        r.CandidatesConsidered.Should().Be(1);
        r.Algorithm.Should().Be("None");
    }

    [Fact]
    public void Single_job_exactly_at_budget_is_selected()
    {
        var p = new RenderBudgetPolicy(BudgetMs: 60 * 60_000L); // 60 min
        var r = RenderBudgetPlanner.Plan(new[] { Job("1", 60, 0.5) }, p);

        r.JobsSelected.Should().Be(1);
        r.RemainingBudgetMs.Should().Be(0);
    }

    // ─── DP optimality ─────────────────────────────────────────────────

    [Fact]
    public void DP_beats_greedy_on_classic_knapsack_trap()
    {
        // Greedy by density: (1min, p=0.5) density=0.5, (3min, p=1.0) density=0.333
        // Greedy picks (1min) → can't fit 3min after → total 0.5
        // DP optimal: skip (1min), pick (3min) → total 1.0
        var jobs = new[]
        {
            Job("1", 1, 0.5),
            Job("2", 3, 1.0),
        };
        var p = new RenderBudgetPolicy(BudgetMs: 3 * 60_000L); // 3 min budget

        var r = RenderBudgetPlanner.Plan(jobs, p);

        r.Algorithm.Should().Be("DP");
        r.JobsSelected.Should().Be(1);
        r.SelectedJobIds.Should().ContainSingle().Which.Should().Be(jobs[1].JobId);
        r.TotalPriorityScore.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void DP_picks_two_smaller_over_one_larger_when_priority_warrants()
    {
        // Budget 5min. (5min, p=0.6) vs (2min, p=0.4) + (3min, p=0.4) = 0.8
        var jobs = new[]
        {
            Job("1", 5, 0.6),
            Job("2", 2, 0.4),
            Job("3", 3, 0.4),
        };
        var p = new RenderBudgetPolicy(BudgetMs: 5 * 60_000L);

        var r = RenderBudgetPlanner.Plan(jobs, p);

        r.JobsSelected.Should().Be(2);
        r.SelectedJobIds.Should().NotContain(jobs[0].JobId);
        r.TotalPriorityScore.Should().BeApproximately(0.8, 1e-9);
    }

    [Fact]
    public void DP_picks_one_larger_over_two_smaller_when_priority_warrants()
    {
        // Budget 5min. (5min, p=0.9) clearly beats (2min, 0.3) + (3min, 0.4) = 0.7
        var jobs = new[]
        {
            Job("1", 5, 0.9),
            Job("2", 2, 0.3),
            Job("3", 3, 0.4),
        };
        var p = new RenderBudgetPolicy(BudgetMs: 5 * 60_000L);

        var r = RenderBudgetPlanner.Plan(jobs, p);

        r.JobsSelected.Should().Be(1);
        r.SelectedJobIds[0].Should().Be(jobs[0].JobId);
        r.TotalPriorityScore.Should().BeApproximately(0.9, 1e-9);
    }

    // ─── Greedy fallback ───────────────────────────────────────────────

    [Fact]
    public void Greedy_threshold_by_count_forces_greedy_algorithm()
    {
        var jobs = new[]
        {
            Job("1", 1, 0.5),
            Job("2", 3, 1.0),
        };
        var p = new RenderBudgetPolicy(
            BudgetMs:                 3 * 60_000L,
            GreedyThresholdJobCount:  1); // forces greedy because 2 > 1

        var r = RenderBudgetPlanner.Plan(jobs, p);

        r.Algorithm.Should().Be("Greedy");
        // Greedy picks the high-density 1min/0.5 first then can't fit 3min
        r.JobsSelected.Should().Be(1);
        r.SelectedJobIds[0].Should().Be(jobs[0].JobId);
        r.TotalPriorityScore.Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void Greedy_threshold_by_budget_forces_greedy_algorithm()
    {
        var jobs = new[] { Job("1", 30, 0.5), Job("2", 60, 0.6) };
        var p = new RenderBudgetPolicy(
            BudgetMs:                  120 * 60_000L,  // 2h budget = 120 min
            GreedyThresholdBudgetMin:  60);            // forces greedy because 120 > 60

        var r = RenderBudgetPlanner.Plan(jobs, p);

        r.Algorithm.Should().Be("Greedy");
        // Both fit (90 min ≤ 120 min)
        r.JobsSelected.Should().Be(2);
    }

    // ─── Never overruns ────────────────────────────────────────────────

    [Fact]
    public void Total_duration_never_exceeds_budget()
    {
        var rng = new Random(42);
        var jobs = Enumerable.Range(1, 20)
            .Select(i => Job(i.ToString("X"), rng.Next(5, 60), rng.NextDouble()))
            .ToList();
        var p = new RenderBudgetPolicy(BudgetMs: 240 * 60_000L);

        var r = RenderBudgetPlanner.Plan(jobs, p);

        r.TotalEstimatedDurationMs.Should().BeLessOrEqualTo(p.BudgetMs);
        r.RemainingBudgetMs.Should().BeGreaterOrEqualTo(0);
    }

    // ─── Filtering invalid candidates ──────────────────────────────────

    [Fact]
    public void Zero_or_negative_duration_is_dropped()
    {
        var jobs = new[]
        {
            Job("1", 10, 0.5),
            new RenderJobCandidate(Guid.NewGuid(), 0,  0.5, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
            new RenderJobCandidate(Guid.NewGuid(), -1, 0.5, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
        };

        var r = RenderBudgetPlanner.Plan(jobs);

        r.CandidatesConsidered.Should().Be(3);
        r.JobsSelected.Should().Be(1);
        r.SelectedJobIds[0].Should().Be(jobs[0].JobId);
    }

    [Fact]
    public void Zero_priority_is_dropped()
    {
        var jobs = new[]
        {
            Job("1", 10, 0.5),
            Job("2", 10, 0.0),
        };

        var r = RenderBudgetPlanner.Plan(jobs);

        r.JobsSelected.Should().Be(1);
        r.SelectedJobIds[0].Should().Be(jobs[0].JobId);
    }

    [Fact]
    public void Negative_priority_throws()
    {
        var jobs = new[]
        {
            new RenderJobCandidate(Guid.NewGuid(), 60_000, -0.1,
                UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
        };
        var act = () => RenderBudgetPlanner.Plan(jobs);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Priority_above_one_throws()
    {
        var jobs = new[]
        {
            new RenderJobCandidate(Guid.NewGuid(), 60_000, 1.5,
                UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
        };
        var act = () => RenderBudgetPlanner.Plan(jobs);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── Selection ordering ────────────────────────────────────────────

    [Fact]
    public void Selected_ids_are_priority_desc_then_jobid_asc()
    {
        var jobs = new[]
        {
            Job("3", 10, 0.5),
            Job("1", 10, 0.7),
            Job("2", 10, 0.5),
        };
        var p = new RenderBudgetPolicy(BudgetMs: 60 * 60_000L);

        var r = RenderBudgetPlanner.Plan(jobs, p);

        r.JobsSelected.Should().Be(3);
        r.SelectedJobIds[0].Should().Be(jobs[1].JobId); // priority 0.7
        r.SelectedJobIds[1].Should().Be(jobs[2].JobId); // priority 0.5, id "2"
        r.SelectedJobIds[2].Should().Be(jobs[0].JobId); // priority 0.5, id "3"
    }

    // ─── All-fit happy path ────────────────────────────────────────────

    [Fact]
    public void All_jobs_selected_when_total_fits_budget()
    {
        var jobs = new[]
        {
            Job("1", 30, 0.4),
            Job("2", 45, 0.6),
            Job("3", 60, 0.8),
        };
        // Total 135 min < 240 budget
        var r = RenderBudgetPlanner.Plan(jobs);

        r.JobsSelected.Should().Be(3);
        r.TotalEstimatedDurationMs.Should().Be(135 * 60_000L);
        r.TotalPriorityScore.Should().BeApproximately(1.8, 1e-9);
    }

    // ─── Tie-break: prefer fewer jobs at equal priority ────────────────

    [Fact]
    public void DP_prefers_fewer_jobs_when_priorities_tie()
    {
        // Budget 6min. Two equally-good options:
        //   • 1 job: (6min, p=0.6)  — total p=0.6, 1 job
        //   • 3 jobs: (2min, p=0.2) × 3  — total p=0.6, 3 jobs
        // Tie-break: fewer jobs wins.
        var jobs = new[]
        {
            Job("a", 6, 0.6),
            Job("b", 2, 0.2),
            Job("c", 2, 0.2),
            Job("d", 2, 0.2),
        };
        var p = new RenderBudgetPolicy(BudgetMs: 6 * 60_000L);

        var r = RenderBudgetPlanner.Plan(jobs, p);

        r.JobsSelected.Should().Be(1);
        r.SelectedJobIds[0].Should().Be(jobs[0].JobId);
        r.TotalPriorityScore.Should().BeApproximately(0.6, 1e-9);
    }

    // ─── Sub-minute budget edge case ───────────────────────────────────

    [Fact]
    public void Sub_minute_budget_yields_no_selection()
    {
        var jobs = new[] { Job("1", 1, 0.5) };
        var p = new RenderBudgetPolicy(BudgetMs: 30_000L); // 30 seconds

        var r = RenderBudgetPlanner.Plan(jobs, p);

        // 1-min item rounded UP to 1 min, budget rounded DOWN to 0 min → can't fit
        r.JobsSelected.Should().Be(0);
        r.Algorithm.Should().Be("None");
    }

    // ─── Purity ────────────────────────────────────────────────────────

    [Fact]
    public void Two_runs_with_same_inputs_produce_equal_plans()
    {
        var rng = new Random(7);
        var jobs = Enumerable.Range(1, 30)
            .Select(i => Job(i.ToString("X"), rng.Next(5, 90), rng.NextDouble()))
            .ToList();

        var r1 = RenderBudgetPlanner.Plan(jobs);
        var r2 = RenderBudgetPlanner.Plan(jobs);

        r1.JobsSelected.Should().Be(r2.JobsSelected);
        r1.TotalEstimatedDurationMs.Should().Be(r2.TotalEstimatedDurationMs);
        r1.TotalPriorityScore.Should().BeApproximately(r2.TotalPriorityScore, 1e-12);
        r1.SelectedJobIds.Should().Equal(r2.SelectedJobIds);
        r1.Algorithm.Should().Be(r2.Algorithm);
    }

    // ─── Greedy correctness (when greedy IS optimal) ───────────────────

    [Fact]
    public void Greedy_matches_DP_when_density_ordering_is_optimal()
    {
        // (10min, p=0.9), (20min, p=0.6), (30min, p=0.3)
        // Densities: 0.09, 0.03, 0.01
        // Budget 30 min: greedy picks (10,0.9) then (20,0.6) = 30min, total 1.5 — same as DP.
        var jobs = new[]
        {
            Job("1", 10, 0.9),
            Job("2", 20, 0.6),
            Job("3", 30, 0.3),
        };

        var dpPolicy     = new RenderBudgetPolicy(BudgetMs: 30 * 60_000L);
        var greedyPolicy = new RenderBudgetPolicy(BudgetMs: 30 * 60_000L,
            GreedyThresholdJobCount: 1);

        var dp     = RenderBudgetPlanner.Plan(jobs, dpPolicy);
        var greedy = RenderBudgetPlanner.Plan(jobs, greedyPolicy);

        dp.Algorithm.Should().Be("DP");
        greedy.Algorithm.Should().Be("Greedy");
        dp.TotalPriorityScore.Should().BeApproximately(greedy.TotalPriorityScore, 1e-9);
        dp.SelectedJobIds.Should().BeEquivalentTo(greedy.SelectedJobIds);
    }

    // ─── Input guards ──────────────────────────────────────────────────

    [Fact]
    public void Null_candidates_throws()
    {
        var act = () => RenderBudgetPlanner.Plan(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Zero_or_negative_budget_throws()
    {
        var act = () => RenderBudgetPlanner.Plan(
            Array.Empty<RenderJobCandidate>(),
            new RenderBudgetPolicy(BudgetMs: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void GreedyThresholdJobCount_below_one_throws()
    {
        var act = () => RenderBudgetPlanner.Plan(
            Array.Empty<RenderJobCandidate>(),
            new RenderBudgetPolicy(GreedyThresholdJobCount: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void GreedyThresholdBudgetMin_below_one_throws()
    {
        var act = () => RenderBudgetPlanner.Plan(
            Array.Empty<RenderJobCandidate>(),
            new RenderBudgetPolicy(GreedyThresholdBudgetMin: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── Namespace lint ────────────────────────────────────────────────

    [Fact]
    public void Types_live_in_VideoLab_namespace()
    {
        typeof(RenderBudgetPlanner).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderJobCandidate).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderBudgetPolicy).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderBudgetPlan).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}

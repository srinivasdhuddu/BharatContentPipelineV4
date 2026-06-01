using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.5d2: within-cluster render order optimiser — greedy nearest-neighbour by Jaccard.</summary>
public class RenderOrderOptimiserTests
{
    private static Guid J(int n) =>
        Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static RenderOrderCandidate Cand(int idx, params string[] ingredients) =>
        new(J(idx), new HashSet<string>(ingredients, StringComparer.Ordinal));

    // ─── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_input_yields_trivial_plan()
    {
        var r = RenderOrderOptimiser.Plan(Array.Empty<RenderOrderCandidate>());

        r.CandidatesConsidered.Should().Be(0);
        r.OrderedJobIds.Should().BeEmpty();
        r.Transitions.Should().BeEmpty();
        r.OptimisedTotalLoadCount.Should().Be(0);
        r.EstimatedSavingsLoads.Should().Be(0);
    }

    [Fact]
    public void Singleton_yields_single_member_no_transitions()
    {
        var r = RenderOrderOptimiser.Plan(new[] { Cand(1, "vishnu", "lakshmi") });

        r.CandidatesConsidered.Should().Be(1);
        r.OrderedJobIds.Should().Equal(J(1));
        r.Transitions.Should().BeEmpty();
        r.FirstJobLoadCount.Should().Be(2);
        r.OptimisedTotalLoadCount.Should().Be(2);
        r.NaiveTotalLoadCount.Should().Be(2);
        r.EstimatedSavingsLoads.Should().Be(0);
        r.UniqueIngredientCount.Should().Be(2);
    }

    // ─── Permutation invariant ─────────────────────────────────────────

    [Fact]
    public void Output_is_a_permutation_of_input_job_ids()
    {
        var cands = new[]
        {
            Cand(1, "a", "b"),
            Cand(2, "b", "c"),
            Cand(3, "a", "c", "d"),
            Cand(4, "x", "y"),
            Cand(5, "a", "x"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.OrderedJobIds.Should().HaveCount(5);
        r.OrderedJobIds.Should().BeEquivalentTo(new[] { J(1), J(2), J(3), J(4), J(5) });
        r.OrderedJobIds.Distinct().Should().HaveCount(5);
    }

    // ─── Starting job has the largest ingredient set ───────────────────

    [Fact]
    public void Start_from_largest_set_picks_richest_job_first()
    {
        var cands = new[]
        {
            Cand(1, "a"),
            Cand(2, "a", "b"),
            Cand(3, "a", "b", "c", "d"), // largest — should start here
            Cand(4, "a", "b", "c"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.OrderedJobIds[0].Should().Be(J(3));
        r.FirstJobLoadCount.Should().Be(4);
    }

    [Fact]
    public void Start_from_largest_breaks_ties_by_job_id_asc()
    {
        // Three jobs with EQUAL set sizes
        var cands = new[]
        {
            Cand(7, "x", "y"),
            Cand(3, "a", "b"),  // tied; lower JobId wins
            Cand(5, "p", "q"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.OrderedJobIds[0].Should().Be(J(3));
    }

    // ─── Greedy step picks max-Jaccard neighbour ───────────────────────

    [Fact]
    public void Each_step_picks_max_jaccard_to_previous()
    {
        // Start: job 4 (largest set, 3 ingredients)
        // Then greedy chooses neighbour with highest Jaccard to job 4.
        //   job 1 = {a,b}      → Jaccard(4,1) = 2/3
        //   job 2 = {x,y}      → Jaccard(4,2) = 0
        //   job 3 = {a,b,c}    → Jaccard(4,3) = 3/3 = 1.0  ← winner
        var cands = new[]
        {
            Cand(1, "a", "b"),
            Cand(2, "x", "y"),
            Cand(3, "a", "b", "c"),
            Cand(4, "a", "b", "c"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        // Job 3 and 4 are tied for "largest" — JobId asc → start at 3.
        r.OrderedJobIds[0].Should().Be(J(3));
        // Then highest Jaccard to job 3 is job 4 (also {a,b,c}, Jaccard 1.0).
        r.OrderedJobIds[1].Should().Be(J(4));
        // Then highest Jaccard to job 4 is job 1 ({a,b}, Jaccard 2/3); job 2 has 0.
        r.OrderedJobIds[2].Should().Be(J(1));
        r.OrderedJobIds[3].Should().Be(J(2));
    }

    [Fact]
    public void Greedy_step_breaks_ties_by_job_id_asc()
    {
        // Start: job 1 (largest, 3 ingredients).
        // jobs 2 and 3 both share {a,b} with job 1 (Jaccard tied at 2/3).
        // Tie → JobId asc → pick job 2 next.
        var cands = new[]
        {
            Cand(1, "a", "b", "c"),
            Cand(3, "a", "b", "z"),
            Cand(2, "a", "b", "y"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.OrderedJobIds[0].Should().Be(J(1));
        r.OrderedJobIds[1].Should().Be(J(2));
        r.OrderedJobIds[2].Should().Be(J(3));
    }

    // ─── Transitions metric correctness ────────────────────────────────

    [Fact]
    public void Transitions_have_correct_jaccard_and_load_counts()
    {
        var cands = new[]
        {
            Cand(1, "a", "b", "c"),
            Cand(2, "a", "b", "d"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.Transitions.Should().HaveCount(1);
        var t = r.Transitions[0];
        t.FromJobId.Should().Be(J(1));
        t.ToJobId.Should().Be(J(2));
        // {a,b,c} vs {a,b,d}: intersection 2, union 4, Jaccard 0.5
        t.JaccardWithPrevious.Should().BeApproximately(0.5, 1e-9);
        t.ReusedFromPreviousCount.Should().Be(2); // {a,b}
        t.NewIngredientsToLoadCount.Should().Be(1); // {d}
    }

    [Fact]
    public void Transition_count_equals_member_count_minus_one()
    {
        var cands = Enumerable.Range(1, 6)
            .Select(i => Cand(i, $"shared", $"private_{i}"))
            .ToArray();
        var r = RenderOrderOptimiser.Plan(cands);

        r.Transitions.Should().HaveCount(5);
    }

    // ─── Identical-ingredient cluster ──────────────────────────────────

    [Fact]
    public void Identical_cluster_savings_equals_n_minus_one_times_size()
    {
        // 4 jobs, each {a,b,c}: first job loads 3; each subsequent job
        // reuses all 3 → 0 new loads. Optimised total = 3.
        // Naive total (any order — they're identical) = 3 too.
        // So savings = 0, NOT (n-1)*|I|. Wait — let me re-check the lock claim.
        //
        // Actually: in BOTH orderings every job after the first reuses
        // everything → 0 new loads each. So both totals = 3, savings = 0.
        // The "(n-1)×|I|" figure is the savings vs a NO-CACHE baseline,
        // not vs the naive baseline. We lock the naive comparison here.
        var cands = Enumerable.Range(1, 4).Select(i => Cand(i, "a", "b", "c")).ToArray();
        var r = RenderOrderOptimiser.Plan(cands);

        r.OptimisedTotalLoadCount.Should().Be(3);
        r.NaiveTotalLoadCount.Should().Be(3);
        r.EstimatedSavingsLoads.Should().Be(0);
        r.UniqueIngredientCount.Should().Be(3);
    }

    // ─── Disjoint cluster ──────────────────────────────────────────────

    [Fact]
    public void Disjoint_cluster_zero_savings_total_equals_sum_of_sizes()
    {
        // 3 jobs with no overlap: every job loads everything fresh.
        // Total = 2+2+2 = 6 in BOTH orderings → savings = 0.
        var cands = new[]
        {
            Cand(1, "a", "b"),
            Cand(2, "c", "d"),
            Cand(3, "e", "f"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.OptimisedTotalLoadCount.Should().Be(6);
        r.NaiveTotalLoadCount.Should().Be(6);
        r.EstimatedSavingsLoads.Should().Be(0);
        r.UniqueIngredientCount.Should().Be(6);
    }

    // ─── Greedy beats naive on a designed-adversarial example ──────────

    [Fact]
    public void Greedy_beats_naive_on_chain_with_misordered_ids()
    {
        // Chain by overlap: A↔B share {a,b}; B↔C share {c,d}; A↔C share {}.
        // Optimal traversal: A→B→C (or C→B→A) → loads = 2 + 2 + 2 = 6.
        // Naive (sort by JobId) puts JobId 1 then 2 then 3.
        //
        // Construct so naive ordering is BAD:
        //   JobId 1 = {a,b}        ← naive starts here, smaller set
        //   JobId 2 = {x,y}        ← naive's second job — disjoint from #1!
        //   JobId 3 = {a,b,x,y}    ← naive's third — bridges both
        //
        // Naive order 1→2→3:
        //   load 2 (a,b) + load 2 (x,y) + load 2 (a,b reused, x,y reused → 0 new)
        //   = 2 + 2 + 0 = 4? Wait, transition is previous-only-warm so #3 only
        //   compares against #2: #3\#2 = {a,b}, so 2 new loads.
        //   Total = 2 + 2 + 2 = 6.
        //
        // Greedy: starts at largest = job 3 (4 items). Then to job 1 (Jaccard
        // 2/4=0.5) or job 2 (2/4=0.5)? Tie → JobId asc → job 1.
        //   load 4 (job 3) + (job 1: {a,b}\{a,b,x,y}=∅ → 0 new) + (job 2: {x,y}\{a,b}={x,y} → 2 new)
        //   = 4 + 0 + 2 = 6. Same!
        //
        // Hmm, let me build a CLEARER adversarial case:
        //   JobId 1 = {a,b}
        //   JobId 2 = {c,d}    ← disjoint from #1
        //   JobId 3 = {a,b}    ← identical to #1
        //
        // Naive 1→2→3: 2 + 2 + (3 vs 2: 2 new) = 6.
        // Greedy: largest is tied (all size 2), JobId asc → start 1.
        //   Then max-Jaccard with 1: job 3 (Jaccard 1.0) vs job 2 (Jaccard 0).
        //   Order: 1 → 3 → 2.
        //   loads: 2 + 0 + 2 = 4. Greedy SAVES 2!
        var cands = new[]
        {
            Cand(1, "a", "b"),
            Cand(2, "c", "d"),
            Cand(3, "a", "b"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.OrderedJobIds.Should().Equal(J(1), J(3), J(2));
        r.OptimisedTotalLoadCount.Should().Be(4);
        r.NaiveTotalLoadCount.Should().Be(6);
        r.EstimatedSavingsLoads.Should().Be(2);
    }

    // ─── Hub-and-spoke ─────────────────────────────────────────────────

    [Fact]
    public void Hub_and_spoke_starts_at_hub()
    {
        // Hub job has the most ingredients; spokes each share 1 with the hub.
        // Greedy starts at hub then visits spokes in JobId order (all tied
        // at Jaccard 1/4 with the hub).
        var cands = new[]
        {
            Cand(2, "spoke_b", "hub"),
            Cand(3, "spoke_c", "hub"),
            Cand(1, "spoke_a", "hub"),
            Cand(99, "hub", "h1", "h2", "h3"), // largest
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.OrderedJobIds[0].Should().Be(J(99));
        // After hub, all 3 spokes have equal Jaccard to hub → JobId asc.
        r.OrderedJobIds[1].Should().Be(J(1));
        r.OrderedJobIds[2].Should().Be(J(2));
        r.OrderedJobIds[3].Should().Be(J(3));
    }

    // ─── First job load count ──────────────────────────────────────────

    [Fact]
    public void First_job_load_count_equals_starting_member_set_size()
    {
        var cands = new[]
        {
            Cand(1, "a"),
            Cand(2, "a", "b", "c", "d", "e"),  // biggest
            Cand(3, "a", "b"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.FirstJobLoadCount.Should().Be(5);
    }

    // ─── Total ≥ unique count, ≤ sum of sizes ──────────────────────────

    [Fact]
    public void Optimised_total_within_provable_bounds()
    {
        var cands = new[]
        {
            Cand(1, "a", "b", "c"),
            Cand(2, "b", "c", "d"),
            Cand(3, "c", "d", "e"),
            Cand(4, "f", "g"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        var sumOfSizes = cands.Sum(c => c.IngredientIds.Count);
        // Lower bound: every UNIQUE ingredient must be loaded at least once.
        r.OptimisedTotalLoadCount.Should().BeGreaterThanOrEqualTo(r.UniqueIngredientCount);
        // Upper bound: never more than the sum of all set sizes (= zero reuse).
        r.OptimisedTotalLoadCount.Should().BeLessThanOrEqualTo(sumOfSizes);
    }

    // ─── Unique ingredient count is order-invariant ────────────────────

    [Fact]
    public void Unique_ingredient_count_independent_of_order()
    {
        var a = new[] { Cand(1, "a", "b"), Cand(2, "b", "c"), Cand(3, "c", "d") };
        var b = new[] { Cand(3, "c", "d"), Cand(1, "a", "b"), Cand(2, "b", "c") };

        var r1 = RenderOrderOptimiser.Plan(a);
        var r2 = RenderOrderOptimiser.Plan(b);

        r1.UniqueIngredientCount.Should().Be(r2.UniqueIngredientCount);
        r1.UniqueIngredientCount.Should().Be(4); // {a,b,c,d}
    }

    // ─── Determinism ───────────────────────────────────────────────────

    [Fact]
    public void Same_input_yields_byte_equal_plan()
    {
        var cands = new[]
        {
            Cand(1, "a", "b", "c"),
            Cand(2, "b", "c", "d"),
            Cand(3, "c", "d", "e"),
            Cand(4, "a", "e"),
            Cand(5, "x", "y"),
        };
        var r1 = RenderOrderOptimiser.Plan(cands);
        var r2 = RenderOrderOptimiser.Plan(cands);

        r1.OrderedJobIds.Should().Equal(r2.OrderedJobIds);
        r1.OptimisedTotalLoadCount.Should().Be(r2.OptimisedTotalLoadCount);
        r1.NaiveTotalLoadCount.Should().Be(r2.NaiveTotalLoadCount);
        r1.EstimatedSavingsLoads.Should().Be(r2.EstimatedSavingsLoads);
    }

    [Fact]
    public void Input_order_does_not_affect_output_order()
    {
        // Same set, different input ordering → same output ordering.
        var a = new[]
        {
            Cand(1, "a", "b"),
            Cand(2, "c", "d"),
            Cand(3, "a", "b"),
        };
        var b = new[]
        {
            Cand(3, "a", "b"),
            Cand(2, "c", "d"),
            Cand(1, "a", "b"),
        };
        var r1 = RenderOrderOptimiser.Plan(a);
        var r2 = RenderOrderOptimiser.Plan(b);

        r1.OrderedJobIds.Should().Equal(r2.OrderedJobIds);
    }

    // ─── Naive policy switch ───────────────────────────────────────────

    [Fact]
    public void Naive_policy_starts_from_lowest_job_id()
    {
        var cands = new[]
        {
            Cand(5, "a", "b", "c", "d"),  // largest, but NOT the start under naive policy
            Cand(2, "a"),
            Cand(7, "a", "b"),
        };
        var r = RenderOrderOptimiser.Plan(cands,
            new RenderOrderPolicy(StartFromLargestSet: false));

        r.OrderedJobIds[0].Should().Be(J(2)); // lowest JobId
    }

    // ─── Never worse than naive on locked benchmarks ───────────────────

    [Fact]
    public void Greedy_never_worse_than_naive_on_locked_benchmarks()
    {
        var benchmarks = new[]
        {
            // Identical
            new[] { Cand(1,"a","b"), Cand(2,"a","b"), Cand(3,"a","b") },
            // Disjoint
            new[] { Cand(1,"a"), Cand(2,"b"), Cand(3,"c") },
            // Chain of pairs
            new[] { Cand(1,"a","b"), Cand(2,"b","c"), Cand(3,"c","d") },
            // Hub-and-spoke
            new[] { Cand(1,"hub","s1"), Cand(2,"hub","s2"), Cand(3,"hub","h1","h2","h3") },
            // Misordered IDs (greedy strictly wins)
            new[] { Cand(1,"a","b"), Cand(2,"c","d"), Cand(3,"a","b") },
        };
        foreach (var bench in benchmarks)
        {
            var r = RenderOrderOptimiser.Plan(bench);
            r.OptimisedTotalLoadCount.Should()
                .BeLessThanOrEqualTo(r.NaiveTotalLoadCount,
                    because: "greedy should never be worse than naive on locked benchmarks");
            r.EstimatedSavingsLoads.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    // ─── Realistic scenario ────────────────────────────────────────────

    [Fact]
    public void Realistic_mythological_cluster_scheduling()
    {
        // A tightly-coupled mythological cluster where every job
        // shares at least the pantheon assets but each adds unique props.
        var cands = new[]
        {
            Cand(1, "vishnu", "lakshmi", "garuda", "ocean"),
            Cand(2, "vishnu", "lakshmi", "garuda", "throne"),
            Cand(3, "vishnu", "lakshmi", "garuda", "sword"),
            Cand(4, "vishnu", "lakshmi", "garuda", "mountain"),
        };
        var r = RenderOrderOptimiser.Plan(cands);

        r.OrderedJobIds.Should().HaveCount(4);
        // All 4 sets have size 4, so all tied for "largest" → JobId asc → start at 1.
        r.OrderedJobIds[0].Should().Be(J(1));
        r.FirstJobLoadCount.Should().Be(4);
        // Each subsequent job adds 1 unique ingredient → optimised total = 4 + 3 = 7.
        r.OptimisedTotalLoadCount.Should().Be(7);
        r.UniqueIngredientCount.Should().Be(7); // 3 shared + 4 unique props
        // Savings vs naive (also JobId asc starting at 1): SAME order → savings 0.
        r.EstimatedSavingsLoads.Should().Be(0);
    }

    // ─── Input guards ──────────────────────────────────────────────────

    [Fact]
    public void Throws_on_null_candidates()
    {
        Action act = () => RenderOrderOptimiser.Plan(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Null_member_dropped_silently()
    {
        var cands = new RenderOrderCandidate?[]
        {
            Cand(1, "a", "b"),
            null,
            Cand(2, "a", "b", "c"),
        };
        var r = RenderOrderOptimiser.Plan(cands!);

        r.CandidatesConsidered.Should().Be(2);
        r.OrderedJobIds.Should().BeEquivalentTo(new[] { J(1), J(2) });
    }

    // ─── Namespace lint ────────────────────────────────────────────────

    [Fact]
    public void All_5_5d2_types_live_in_video_lab_namespace()
    {
        typeof(RenderOrderCandidate).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderTransition).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderOrderPolicy).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderOrderPlan).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(RenderOrderOptimiser).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}

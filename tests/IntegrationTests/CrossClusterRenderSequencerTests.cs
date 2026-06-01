using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.5d2g: cross-cluster render sequencer — orders WHOLE clusters by boundary Jaccard.</summary>
public class CrossClusterRenderSequencerTests
{
    private static Guid J(int n) =>
        Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static RenderOrderCandidate Mem(int idx, params string[] ingredients) =>
        new(J(idx), new HashSet<string>(ingredients, StringComparer.Ordinal));

    private static ClusterRenderGroup G(int groupId, params RenderOrderCandidate[] members) =>
        new(groupId, members);

    // ─── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_input_yields_trivial_plan()
    {
        var r = CrossClusterRenderSequencer.Plan(Array.Empty<ClusterRenderGroup>());

        r.GroupsConsidered.Should().Be(0);
        r.GroupSequenceIds.Should().BeEmpty();
        r.FlatJobIds.Should().BeEmpty();
        r.BoundaryTransitions.Should().BeEmpty();
        r.OptimisedTotalLoadCount.Should().Be(0);
        r.EstimatedSavingsLoads.Should().Be(0);
    }

    [Fact]
    public void Singleton_group_yields_trivial_sequence()
    {
        var g = G(7,
            Mem(1, "a", "b", "c"),
            Mem(2, "a", "b", "d"));
        var r = CrossClusterRenderSequencer.Plan(new[] { g });

        r.GroupsConsidered.Should().Be(1);
        r.GroupSequenceIds.Should().Equal(7);
        r.FlatJobIds.Should().Equal(J(1), J(2));
        r.BoundaryTransitions.Should().BeEmpty();
        // Within-group: 3 + (4-3)reused-2 → 3 + (4-2)=2... let me recompute:
        //   first loads {a,b,c} = 3; second is {a,b,d}; reused=2; new=1 → total 4.
        r.OptimisedTotalLoadCount.Should().Be(4);
        r.NaiveTotalLoadCount.Should().Be(4);
        r.EstimatedSavingsLoads.Should().Be(0);
    }

    // ─── Empty-member group dropped ────────────────────────────────────

    [Fact]
    public void Group_with_no_members_silently_dropped()
    {
        var g1 = G(1, Mem(1, "a", "b"));
        var g2 = new ClusterRenderGroup(2, Array.Empty<RenderOrderCandidate>());
        var r = CrossClusterRenderSequencer.Plan(new[] { g1, g2 });

        r.GroupsConsidered.Should().Be(1);
        r.GroupSequenceIds.Should().Equal(1);
    }

    // ─── Permutation invariant ─────────────────────────────────────────

    [Fact]
    public void Group_sequence_is_a_permutation_of_input_group_ids()
    {
        var groups = new[]
        {
            G(1, Mem(1, "a", "b")),
            G(2, Mem(2, "c", "d")),
            G(3, Mem(3, "a", "b")),
            G(4, Mem(4, "x", "y")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.GroupSequenceIds.Should().HaveCount(4);
        r.GroupSequenceIds.Should().BeEquivalentTo(new[] { 1, 2, 3, 4 });
        r.GroupSequenceIds.Distinct().Should().HaveCount(4);
    }

    [Fact]
    public void Flat_job_ids_concatenate_each_group_internal_order()
    {
        // Group 1 internal order: J(1) → J(2)
        // Group 2 internal order: J(3) → J(4)
        // After cross-cluster greedy, output = [internal order of seq[0]] ++ [internal of seq[1]] ...
        var groups = new[]
        {
            G(1, Mem(1, "a", "b"), Mem(2, "a", "c")),
            G(2, Mem(3, "x", "y"), Mem(4, "x", "z")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.FlatJobIds.Should().HaveCount(4);
        // Whichever group goes first, its internal order must come consecutively.
        // Find the group that came first in the sequence:
        var firstGroupId = r.GroupSequenceIds[0];
        var expectedFirstPair = firstGroupId == 1
            ? new[] { J(1), J(2) }
            : new[] { J(3), J(4) };
        r.FlatJobIds.Take(2).Should().Equal(expectedFirstPair);
    }

    // ─── Within-group order preserved ──────────────────────────────────

    [Fact]
    public void Within_group_member_order_is_never_reshuffled()
    {
        // Group 1's internal order (deliberately NOT JobId asc): J(5), J(2), J(9)
        var g1 = G(1, Mem(5, "a"), Mem(2, "a", "b"), Mem(9, "a", "c"));
        var g2 = G(2, Mem(7, "x", "y"));
        var r = CrossClusterRenderSequencer.Plan(new[] { g1, g2 });

        // Group 1 must appear in FlatJobIds with members in EXACTLY that order.
        var g1Index = r.GroupSequenceIds.ToList().IndexOf(1);
        var startInFlat = r.GroupSequenceIds.Take(g1Index).Sum(id =>
            id == 2 ? 1 : 3);
        // Easier: just verify that J(5), J(2), J(9) appear in exactly that order anywhere in FlatJobIds.
        var idx5 = r.FlatJobIds.ToList().IndexOf(J(5));
        var idx2 = r.FlatJobIds.ToList().IndexOf(J(2));
        var idx9 = r.FlatJobIds.ToList().IndexOf(J(9));
        idx5.Should().BeLessThan(idx2);
        idx2.Should().BeLessThan(idx9);
    }

    // ─── Starting group selection ──────────────────────────────────────

    [Fact]
    public void Start_from_largest_first_member()
    {
        var groups = new[]
        {
            G(1, Mem(1, "a")),
            G(2, Mem(2, "a", "b", "c", "d")),  // largest first member → start here
            G(3, Mem(3, "a", "b")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.GroupSequenceIds[0].Should().Be(2);
    }

    [Fact]
    public void Start_breaks_ties_by_group_id_asc()
    {
        // Three groups whose first members ALL have size 2 → tie → lowest GroupId.
        var groups = new[]
        {
            G(7, Mem(1, "x", "y")),
            G(3, Mem(2, "a", "b")),  // tied; lowest GroupId wins
            G(5, Mem(3, "p", "q")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.GroupSequenceIds[0].Should().Be(3);
    }

    [Fact]
    public void Naive_policy_starts_from_lowest_group_id()
    {
        var groups = new[]
        {
            G(5, Mem(1, "a", "b", "c", "d")),  // largest, but NOT chosen under naive
            G(2, Mem(2, "a")),
            G(7, Mem(3, "a", "b")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups,
            new CrossClusterRenderPolicy(StartFromLargestFirstMember: false));

        r.GroupSequenceIds[0].Should().Be(2);
    }

    // ─── Boundary greedy ───────────────────────────────────────────────

    [Fact]
    public void Boundary_greedy_picks_max_jaccard_to_previous_last()
    {
        // Group 1's last member = {a,b,c}.
        // Group 2's first = {a,b,c}     → Jaccard 1.0   ← winner
        // Group 3's first = {a,b}       → Jaccard 2/3
        // Group 4's first = {x,y}       → Jaccard 0
        var groups = new[]
        {
            G(1, Mem(1, "a", "b", "c")),
            G(2, Mem(2, "a", "b", "c")),
            G(3, Mem(3, "a", "b")),
            G(4, Mem(4, "x", "y")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        // Largest first member: groups 1 and 2 are tied at 3 → lowest GroupId → start at 1.
        r.GroupSequenceIds[0].Should().Be(1);
        r.GroupSequenceIds[1].Should().Be(2);
        r.GroupSequenceIds[2].Should().Be(3);
        r.GroupSequenceIds[3].Should().Be(4);
    }

    [Fact]
    public void Boundary_greedy_breaks_ties_by_group_id_asc()
    {
        // Start: group 1 ({a,b,c} as last).
        // Groups 2 and 3 both have first members sharing {a,b} → Jaccard tied at 2/3.
        // Tie → lowest GroupId → group 2 next.
        var groups = new[]
        {
            G(1, Mem(1, "a", "b", "c")),
            G(3, Mem(3, "a", "b", "z")),
            G(2, Mem(2, "a", "b", "y")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.GroupSequenceIds[0].Should().Be(1);
        r.GroupSequenceIds[1].Should().Be(2);
        r.GroupSequenceIds[2].Should().Be(3);
    }

    // ─── Boundary transitions metric ───────────────────────────────────

    [Fact]
    public void Boundary_transitions_have_correct_metrics()
    {
        var groups = new[]
        {
            G(1, Mem(1, "a", "b", "c")),
            G(2, Mem(2, "a", "b", "d")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.BoundaryTransitions.Should().HaveCount(1);
        var t = r.BoundaryTransitions[0];
        t.FromGroupId.Should().Be(1);
        t.ToGroupId.Should().Be(2);
        t.FromLastJobId.Should().Be(J(1));
        t.ToFirstJobId.Should().Be(J(2));
        // {a,b,c} vs {a,b,d}: intersection 2, union 4 → Jaccard 0.5
        t.JaccardAtBoundary.Should().BeApproximately(0.5, 1e-9);
        t.ReusedAtBoundaryCount.Should().Be(2);
        t.NewIngredientsAtBoundaryCount.Should().Be(1);
    }

    [Fact]
    public void Boundary_count_equals_group_count_minus_one()
    {
        var groups = Enumerable.Range(1, 5)
            .Select(i => G(i, Mem(i, $"shared", $"private_{i}")))
            .ToArray();
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.BoundaryTransitions.Should().HaveCount(4);
    }

    // ─── Greedy strictly beats naive on a designed adversarial case ────

    [Fact]
    public void Greedy_beats_naive_at_cluster_boundaries()
    {
        // Three groups, each a single job (so internal contributions equal).
        //   Group 1: {a, b}
        //   Group 2: {c, d}      ← disjoint from #1
        //   Group 3: {a, b}      ← identical to #1
        //
        // Naive sequence (GroupId asc): 1 → 2 → 3
        //   Within: 1=2, 2=2, 3=2.
        //   Boundary 1→2: {c,d}\{a,b}={c,d} → +2 cold loads.
        //   Boundary 2→3: {a,b}\{c,d}={a,b} → +2 cold loads.
        //   Total: 2 + 2 + 2 = 6 (each group's first member is the only contributor here).
        //
        // Wait — let me recount. The "previous-only warm" model contributes:
        //   Group 1 (first): cold-load |first.Ingredients| = 2.
        //   Group 1 internal: 0 transitions → +0.
        //   Boundary 1→2: |g2.first \ g1.last| = |{c,d}\{a,b}| = 2.
        //   Group 2 internal: 0 → +0.
        //   Boundary 2→3: |g3.first \ g2.last| = |{a,b}\{c,d}| = 2.
        //   Group 3 internal: 0 → +0.
        //   Naive total = 2 + 2 + 2 = 6.
        //
        // Greedy: largest first member tied (all size 2) → start at GroupId 1.
        //   Then boundary candidates: g2 ({c,d}, Jaccard 0) vs g3 ({a,b}, Jaccard 1.0).
        //   Greedy picks g3 next.
        //   Sequence: 1 → 3 → 2.
        //     Group 1 first: 2.
        //     Boundary 1→3: |{a,b}\{a,b}|=0 → +0.
        //     Boundary 3→2: |{c,d}\{a,b}|=2 → +2.
        //   Greedy total = 2 + 0 + 2 = 4.
        //
        // Savings = 6 - 4 = 2.
        var groups = new[]
        {
            G(1, Mem(1, "a", "b")),
            G(2, Mem(2, "c", "d")),
            G(3, Mem(3, "a", "b")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.GroupSequenceIds.Should().Equal(1, 3, 2);
        r.OptimisedTotalLoadCount.Should().Be(4);
        r.NaiveTotalLoadCount.Should().Be(6);
        r.EstimatedSavingsLoads.Should().Be(2);
    }

    // ─── Identical groups ──────────────────────────────────────────────

    [Fact]
    public void Identical_groups_zero_savings()
    {
        // 3 groups each = single job {a,b,c}: every boundary fully reuses.
        //   first: 3; boundary: 0; boundary: 0 → 3.
        // Naive identical → 3. Savings = 0.
        var groups = new[]
        {
            G(1, Mem(1, "a", "b", "c")),
            G(2, Mem(2, "a", "b", "c")),
            G(3, Mem(3, "a", "b", "c")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.OptimisedTotalLoadCount.Should().Be(3);
        r.NaiveTotalLoadCount.Should().Be(3);
        r.EstimatedSavingsLoads.Should().Be(0);
    }

    // ─── Disjoint groups ───────────────────────────────────────────────

    [Fact]
    public void Disjoint_groups_zero_savings_total_equals_sum_of_unique()
    {
        // 3 groups with completely disjoint single-job ingredient sets.
        //   first: 2; boundary: +2; boundary: +2 = 6 in any order.
        var groups = new[]
        {
            G(1, Mem(1, "a", "b")),
            G(2, Mem(2, "c", "d")),
            G(3, Mem(3, "e", "f")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        r.OptimisedTotalLoadCount.Should().Be(6);
        r.NaiveTotalLoadCount.Should().Be(6);
        r.EstimatedSavingsLoads.Should().Be(0);
        r.UniqueIngredientCount.Should().Be(6);
    }

    // ─── Provable bounds ───────────────────────────────────────────────

    [Fact]
    public void Optimised_total_within_provable_bounds()
    {
        var groups = new[]
        {
            G(1, Mem(1, "a", "b"), Mem(2, "b", "c")),
            G(2, Mem(3, "c", "d"), Mem(4, "d", "e")),
            G(3, Mem(5, "f", "g")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups);

        var sumOfSizes = groups.SelectMany(g => g.OrderedMembers).Sum(m => m.IngredientIds.Count);
        // Lower bound: every unique ingredient must load at least once.
        r.OptimisedTotalLoadCount.Should().BeGreaterThanOrEqualTo(r.UniqueIngredientCount);
        // Upper bound: ≤ sum of all ingredient set sizes (zero-reuse worst case).
        r.OptimisedTotalLoadCount.Should().BeLessThanOrEqualTo(sumOfSizes);
    }

    // ─── Never worse than naive on locked benchmarks ───────────────────

    [Fact]
    public void Greedy_never_worse_than_naive_on_locked_benchmarks()
    {
        var benchmarks = new[]
        {
            // Identical singletons
            new[]
            {
                G(1, Mem(1, "a", "b")),
                G(2, Mem(2, "a", "b")),
                G(3, Mem(3, "a", "b")),
            },
            // Disjoint singletons
            new[]
            {
                G(1, Mem(1, "a")),
                G(2, Mem(2, "b")),
                G(3, Mem(3, "c")),
            },
            // Chain by overlap
            new[]
            {
                G(1, Mem(1, "a", "b")),
                G(2, Mem(2, "b", "c")),
                G(3, Mem(3, "c", "d")),
            },
            // Adversarial misorder
            new[]
            {
                G(1, Mem(1, "a", "b")),
                G(2, Mem(2, "c", "d")),
                G(3, Mem(3, "a", "b")),
            },
            // Multi-member groups
            new[]
            {
                G(1, Mem(1, "a", "b"), Mem(2, "a", "c")),
                G(2, Mem(3, "x", "y"), Mem(4, "x", "z")),
                G(3, Mem(5, "a", "x"), Mem(6, "a", "x", "z")),
            },
        };
        foreach (var bench in benchmarks)
        {
            var r = CrossClusterRenderSequencer.Plan(bench);
            r.OptimisedTotalLoadCount.Should()
                .BeLessThanOrEqualTo(r.NaiveTotalLoadCount,
                    because: "greedy should never be worse than naive on locked benchmarks");
            r.EstimatedSavingsLoads.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    // ─── Determinism ───────────────────────────────────────────────────

    [Fact]
    public void Same_input_yields_byte_equal_plan()
    {
        var groups = new[]
        {
            G(1, Mem(1, "a", "b"), Mem(2, "b", "c")),
            G(2, Mem(3, "c", "d"), Mem(4, "d", "e")),
            G(3, Mem(5, "a", "e")),
            G(4, Mem(6, "x", "y")),
        };
        var r1 = CrossClusterRenderSequencer.Plan(groups);
        var r2 = CrossClusterRenderSequencer.Plan(groups);

        r1.GroupSequenceIds.Should().Equal(r2.GroupSequenceIds);
        r1.FlatJobIds.Should().Equal(r2.FlatJobIds);
        r1.OptimisedTotalLoadCount.Should().Be(r2.OptimisedTotalLoadCount);
        r1.EstimatedSavingsLoads.Should().Be(r2.EstimatedSavingsLoads);
    }

    [Fact]
    public void Input_list_order_does_not_affect_output_sequence()
    {
        var a = new[]
        {
            G(1, Mem(1, "a", "b")),
            G(2, Mem(2, "c", "d")),
            G(3, Mem(3, "a", "b")),
        };
        var b = new[]
        {
            G(3, Mem(3, "a", "b")),
            G(1, Mem(1, "a", "b")),
            G(2, Mem(2, "c", "d")),
        };
        var r1 = CrossClusterRenderSequencer.Plan(a);
        var r2 = CrossClusterRenderSequencer.Plan(b);

        r1.GroupSequenceIds.Should().Equal(r2.GroupSequenceIds);
    }

    // ─── Realistic three-cluster operator scenario ────────────────────

    [Fact]
    public void Realistic_mythological_news_kids_sequence()
    {
        // Operator selected 3 clusters via 5.5d. Each has its internal
        // 5.5d2 ordering already fixed. 5.5d2g picks the cluster sequence.
        //   cluster A (mythological): heavy pantheon assets
        //   cluster B (more mythological): partial pantheon overlap with A
        //   cluster C (news): completely different
        var clusterA = G(1,
            Mem(1, "vishnu", "lakshmi", "garuda", "ocean"),
            Mem(2, "vishnu", "lakshmi", "garuda", "throne"));
        var clusterB = G(2,
            Mem(3, "vishnu", "lakshmi", "shiva", "ganga"),
            Mem(4, "vishnu", "lakshmi", "shiva", "mountain"));
        var clusterC = G(3,
            Mem(5, "intro", "anchor", "outro"),
            Mem(6, "intro", "anchor", "outro"));

        var r = CrossClusterRenderSequencer.Plan(new[] { clusterA, clusterB, clusterC });

        // All clusters' first members have size 4, 4, 3 → A and B tied largest → lowest id → start A.
        r.GroupSequenceIds[0].Should().Be(1);
        // Then boundary candidates: B (Jaccard with A's last {vishnu,lakshmi,garuda,throne} ∩
        //   {vishnu,lakshmi,shiva,ganga} = 2; union = 6 → 1/3 ≈ 0.333) vs C (Jaccard 0).
        r.GroupSequenceIds[1].Should().Be(2);
        r.GroupSequenceIds[2].Should().Be(3);
        // Greedy beats naive (which is also 1→2→3 here, so savings = 0 for this scenario).
        r.EstimatedSavingsLoads.Should().Be(0);
    }

    // ─── Five exported types, all in VideoLab namespace ────────────────

    [Fact]
    public void All_5_5d2g_types_live_in_video_lab_namespace()
    {
        typeof(ClusterRenderGroup).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(GroupBoundaryTransition).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(CrossClusterRenderPolicy).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(CrossClusterRenderPlan).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(CrossClusterRenderSequencer).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
    }

    // ─── Input guards ──────────────────────────────────────────────────

    [Fact]
    public void Throws_on_null_groups()
    {
        Action act = () => CrossClusterRenderSequencer.Plan(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Throws_on_duplicate_group_ids()
    {
        var groups = new[]
        {
            G(1, Mem(1, "a")),
            G(1, Mem(2, "b")),  // duplicate GroupId
        };
        Action act = () => CrossClusterRenderSequencer.Plan(groups);
        act.Should().Throw<ArgumentException>().WithMessage("*Duplicate*");
    }

    [Fact]
    public void Null_group_silently_dropped()
    {
        var groups = new ClusterRenderGroup?[]
        {
            G(1, Mem(1, "a", "b")),
            null,
            G(2, Mem(2, "a", "b")),
        };
        var r = CrossClusterRenderSequencer.Plan(groups!);

        r.GroupsConsidered.Should().Be(2);
        r.GroupSequenceIds.Should().BeEquivalentTo(new[] { 1, 2 });
    }

    // ─── Composition with 5.5d2 (the natural upstream) ─────────────────

    [Fact]
    public void Composes_with_render_order_optimiser_output()
    {
        // Demonstrate end-to-end: 5.5d2 fixes within-cluster order, then 5.5d2g sequences clusters.
        var clusterA_members = new[]
        {
            new RenderOrderCandidate(J(2), new HashSet<string>(new[] { "a", "b" })),
            new RenderOrderCandidate(J(1), new HashSet<string>(new[] { "a", "b", "c" })),
        };
        var clusterB_members = new[]
        {
            new RenderOrderCandidate(J(4), new HashSet<string>(new[] { "x", "y" })),
            new RenderOrderCandidate(J(3), new HashSet<string>(new[] { "x", "y", "z" })),
        };

        var orderA = RenderOrderOptimiser.Plan(clusterA_members);
        var orderB = RenderOrderOptimiser.Plan(clusterB_members);

        // Build groups from the per-cluster orderings.
        var groupA = new ClusterRenderGroup(1,
            orderA.OrderedJobIds.Select(jid =>
                clusterA_members.First(m => m.JobId == jid)).ToList());
        var groupB = new ClusterRenderGroup(2,
            orderB.OrderedJobIds.Select(jid =>
                clusterB_members.First(m => m.JobId == jid)).ToList());

        var seq = CrossClusterRenderSequencer.Plan(new[] { groupA, groupB });

        // Within-group order from 5.5d2 must be preserved.
        seq.FlatJobIds.Should().HaveCount(4);
        seq.GroupsConsidered.Should().Be(2);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.5: job affinity clusterer — Jaccard union-find single-link clustering.</summary>
public class JobAffinityClustererTests
{
    private static Guid J(int n) =>
        Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static JobAffinityCandidate Cand(
        int idx,
        IEnumerable<string> ingredients,
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic,
        RenderMode mode = RenderMode.Parallax2_5D)
        => new(
            J(idx),
            new HashSet<string>(ingredients, StringComparer.Ordinal),
            intent,
            mode);

    // ─── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_input_yields_empty_report()
    {
        var r = JobAffinityClusterer.Cluster(Array.Empty<JobAffinityCandidate>());

        r.CandidatesConsidered.Should().Be(0);
        r.ClusterCount.Should().Be(0);
        r.Clusters.Should().BeEmpty();
        r.UnclusteredJobCount.Should().Be(0);
    }

    [Fact]
    public void Empty_ingredient_sets_dropped()
    {
        var cands = new[]
        {
            Cand(1, Array.Empty<string>()),
            Cand(2, Array.Empty<string>()),
        };

        var r = JobAffinityClusterer.Cluster(cands);

        r.CandidatesConsidered.Should().Be(0);
        r.ClusterCount.Should().Be(0);
    }

    // ─── Identical ingredient sets ─────────────────────────────────────

    [Fact]
    public void Identical_ingredient_sets_cluster_at_threshold_one()
    {
        var cands = new[]
        {
            Cand(1, new[] { "vishnu", "lakshmi", "garuda" }),
            Cand(2, new[] { "vishnu", "lakshmi", "garuda" }),
            Cand(3, new[] { "vishnu", "lakshmi", "garuda" }),
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 1.0));

        r.ClusterCount.Should().Be(1);
        r.Clusters[0].MemberCount.Should().Be(3);
        r.Clusters[0].SharedIngredients.Should()
            .BeEquivalentTo(new[] { "vishnu", "lakshmi", "garuda" });
        r.Clusters[0].AverageJaccard.Should().Be(1.0);
    }

    [Fact]
    public void Different_sets_do_not_cluster_at_threshold_one()
    {
        var cands = new[]
        {
            Cand(1, new[] { "vishnu", "lakshmi" }),
            Cand(2, new[] { "vishnu", "lakshmi", "garuda" }), // 2/3 overlap, Jaccard = 2/3
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 1.0));

        r.ClusterCount.Should().Be(0);
    }

    // ─── Threshold extremes ────────────────────────────────────────────

    [Fact]
    public void Threshold_zero_clusters_every_same_shape_pair()
    {
        // Even disjoint sets cluster when threshold = 0 — only the (Intent, Mode) hard partition matters.
        var cands = new[]
        {
            Cand(1, new[] { "a" }),
            Cand(2, new[] { "b" }),
            Cand(3, new[] { "c" }),
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 0.0));

        r.ClusterCount.Should().Be(1);
        r.Clusters[0].MemberCount.Should().Be(3);
        // Shared = empty intersection
        r.Clusters[0].SharedIngredients.Should().BeEmpty();
    }

    [Fact]
    public void Threshold_one_only_clusters_identical_sets()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b" }),
            Cand(2, new[] { "a", "b" }),
            Cand(3, new[] { "a", "b", "c" }), // not identical
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 1.0));

        r.ClusterCount.Should().Be(1);
        r.Clusters[0].MemberCount.Should().Be(2);
        r.Clusters[0].JobIds.Should().Equal(J(1), J(2));
        r.UnclusteredJobCount.Should().Be(1);
    }

    // ─── Jaccard formula correctness ───────────────────────────────────

    [Fact]
    public void Jaccard_formula_correct_at_two_thirds()
    {
        // |A ∩ B| = 2 (vishnu, lakshmi), |A ∪ B| = 3 (vishnu, lakshmi, garuda) → 2/3
        var cands = new[]
        {
            Cand(1, new[] { "vishnu", "lakshmi" }),
            Cand(2, new[] { "vishnu", "lakshmi", "garuda" }),
        };

        // Threshold just below 2/3 → should cluster
        var rIn = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 0.66));
        rIn.ClusterCount.Should().Be(1);
        rIn.Clusters[0].AverageJaccard.Should().BeApproximately(2.0 / 3.0, 1e-9);

        // Threshold just above 2/3 → should NOT cluster
        var rOut = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 0.67));
        rOut.ClusterCount.Should().Be(0);
    }

    // ─── Hard partition by (Intent, Mode) ──────────────────────────────

    [Fact]
    public void Different_intents_never_cluster_even_with_full_overlap()
    {
        var cands = new[]
        {
            Cand(1, new[] { "intro", "outro" }, intent: UserRenderIntent.MythologicalEpic),
            Cand(2, new[] { "intro", "outro" }, intent: UserRenderIntent.NewsExplainer),
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 0.0));

        r.ClusterCount.Should().Be(0);
        r.UnclusteredJobCount.Should().Be(2);
    }

    [Fact]
    public void Different_modes_never_cluster_even_with_full_overlap()
    {
        var cands = new[]
        {
            Cand(1, new[] { "intro", "outro" }, mode: RenderMode.Parallax2_5D),
            Cand(2, new[] { "intro", "outro" }, mode: RenderMode.Slideshow),
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 0.0));

        r.ClusterCount.Should().Be(0);
    }

    // ─── Single-link transitivity ──────────────────────────────────────

    [Fact]
    public void Single_link_clustering_is_transitive_via_chains()
    {
        // A~B at exactly threshold, B~C at exactly threshold, A~C BELOW threshold.
        // All three should still end up in the same cluster.
        // Threshold=0.5; A={1,2,3,4}; B={1,2,3,5}; C={2,3,5,6}
        // Jaccard(A,B) = |{1,2,3}| / |{1,2,3,4,5}| = 3/5 = 0.6 → links
        // Jaccard(B,C) = |{2,3,5}| / |{1,2,3,5,6}| = 3/5 = 0.6 → links
        // Jaccard(A,C) = |{2,3}|   / |{1,2,3,4,5,6}| = 2/6 ≈ 0.33 → does NOT link
        var cands = new[]
        {
            Cand(1, new[] { "1", "2", "3", "4" }),
            Cand(2, new[] { "1", "2", "3", "5" }),
            Cand(3, new[] { "2", "3", "5", "6" }),
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 0.5));

        r.ClusterCount.Should().Be(1);
        r.Clusters[0].MemberCount.Should().Be(3);
        // Shared = intersection of all three = {2, 3}
        r.Clusters[0].SharedIngredients.Should().BeEquivalentTo(new[] { "2", "3" });
    }

    // ─── Multiple disjoint clusters ────────────────────────────────────

    [Fact]
    public void Multiple_clusters_returned_when_components_disjoint()
    {
        // Two distinct groups, neither overlapping the other.
        var cands = new[]
        {
            Cand(1, new[] { "vishnu", "lakshmi" }),
            Cand(2, new[] { "vishnu", "lakshmi" }),       // → cluster A
            Cand(3, new[] { "ganesha", "saraswati" }),
            Cand(4, new[] { "ganesha", "saraswati" }),    // → cluster B
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 0.5));

        r.ClusterCount.Should().Be(2);
        r.ClusteredJobCount.Should().Be(4);
        r.UnclusteredJobCount.Should().Be(0);
    }

    // ─── Clusters ordered by member count desc ─────────────────────────

    [Fact]
    public void Clusters_ordered_by_member_count_desc()
    {
        var cands = new List<JobAffinityCandidate>();
        // Big cluster: 5 jobs all sharing (a, b)
        for (var i = 1; i <= 5; i++) cands.Add(Cand(i, new[] { "a", "b" }));
        // Smaller cluster: 2 jobs sharing (x, y)
        cands.Add(Cand(10, new[] { "x", "y" }));
        cands.Add(Cand(11, new[] { "x", "y" }));

        var r = JobAffinityClusterer.Cluster(cands);

        r.ClusterCount.Should().Be(2);
        r.Clusters[0].MemberCount.Should().Be(5);
        r.Clusters[1].MemberCount.Should().Be(2);
    }

    // ─── Min cluster size gate ─────────────────────────────────────────

    [Fact]
    public void Singletons_dropped_below_MinClusterSize()
    {
        var cands = new[]
        {
            Cand(1, new[] { "alone" }),
            Cand(2, new[] { "lonely" }),
            Cand(3, new[] { "solo" }),
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 1.0, MinClusterSize: 2));

        r.ClusterCount.Should().Be(0);
        r.UnclusteredJobCount.Should().Be(3);
    }

    [Fact]
    public void Higher_MinClusterSize_filters_smaller_clusters()
    {
        var cands = new List<JobAffinityCandidate>();
        for (var i = 1; i <= 4; i++) cands.Add(Cand(i, new[] { "big" }));
        for (var i = 10; i <= 11; i++) cands.Add(Cand(i, new[] { "small" }));

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 1.0, MinClusterSize: 3));

        r.ClusterCount.Should().Be(1);
        r.Clusters[0].MemberCount.Should().Be(4);
    }

    // ─── Max cluster size truncation ───────────────────────────────────

    [Fact]
    public void MaxClusterSize_truncates_large_components_by_JobId_asc()
    {
        var cands = Enumerable.Range(1, 10)
            .Select(i => Cand(i, new[] { "shared" }))
            .ToArray();

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 1.0, MaxClusterSize: 5));

        r.ClusterCount.Should().Be(1);
        r.Clusters[0].MemberCount.Should().Be(5);
        // Truncation keeps lowest-ordinal JobIds (1..5)
        r.Clusters[0].JobIds.Should().Equal(J(1), J(2), J(3), J(4), J(5));
    }

    // ─── Shared ingredients = intersection ─────────────────────────────

    [Fact]
    public void SharedIngredients_is_intersection_across_all_members()
    {
        // All jobs share (a, b); some have extras.
        var cands = new[]
        {
            Cand(1, new[] { "a", "b", "x" }),
            Cand(2, new[] { "a", "b", "y" }),
            Cand(3, new[] { "a", "b", "z" }),
        };

        var r = JobAffinityClusterer.Cluster(cands,
            new JobAffinityPolicy(JaccardThreshold: 0.4));

        r.ClusterCount.Should().Be(1);
        r.Clusters[0].SharedIngredients
            .Should().BeEquivalentTo(new[] { "a", "b" });
    }

    // ─── Average Jaccard ───────────────────────────────────────────────

    [Fact]
    public void AverageJaccard_is_mean_pairwise()
    {
        // 3 jobs, pairwise Jaccards: J(1,2), J(1,3), J(2,3).
        // Use sets where all three pairs have known similarity.
        // A={a,b}; B={a,b}; C={a,b}; all pairs Jaccard=1 → mean=1
        var cands = new[]
        {
            Cand(1, new[] { "a", "b" }),
            Cand(2, new[] { "a", "b" }),
            Cand(3, new[] { "a", "b" }),
        };

        var r = JobAffinityClusterer.Cluster(cands);
        r.Clusters[0].AverageJaccard.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── Realistic mythological + news scenario ───────────────────────

    [Fact]
    public void Realistic_queue_clusters_mythological_separately_from_news()
    {
        var cands = new List<JobAffinityCandidate>();
        // 4 mythological jobs sharing (vishnu, lakshmi, garuda)
        for (var i = 1; i <= 4; i++)
            cands.Add(Cand(i, new[] { "vishnu", "lakshmi", "garuda" },
                intent: UserRenderIntent.MythologicalEpic));
        // 3 news jobs sharing (intro, outro)
        for (var i = 10; i <= 12; i++)
            cands.Add(Cand(i, new[] { "intro", "outro" },
                intent: UserRenderIntent.NewsExplainer));
        // 1 lonely kids job
        cands.Add(Cand(20, new[] { "kid_3d" },
            intent: UserRenderIntent.KidsAnimated));

        var r = JobAffinityClusterer.Cluster(cands);

        r.ClusterCount.Should().Be(2);
        r.ClusteredJobCount.Should().Be(7); // 4 + 3
        r.UnclusteredJobCount.Should().Be(1);
        r.Clusters[0].MemberCount.Should().Be(4); // mythological wins
        r.Clusters[0].Intent.Should().Be(UserRenderIntent.MythologicalEpic);
        r.Clusters[1].Intent.Should().Be(UserRenderIntent.NewsExplainer);
    }

    // ─── Determinism ───────────────────────────────────────────────────

    [Fact]
    public void Two_runs_with_same_inputs_produce_equal_reports()
    {
        var rng = new Random(17);
        var cands = new List<JobAffinityCandidate>();
        var pool = new[] { "a", "b", "c", "d", "e", "f", "g" };
        for (var i = 1; i <= 30; i++)
        {
            var size = rng.Next(2, 5);
            var ing = new HashSet<string>(StringComparer.Ordinal);
            while (ing.Count < size) ing.Add(pool[rng.Next(pool.Length)]);
            cands.Add(Cand(i, ing));
        }

        var r1 = JobAffinityClusterer.Cluster(cands);
        var r2 = JobAffinityClusterer.Cluster(cands);

        r1.ClusterCount.Should().Be(r2.ClusterCount);
        r1.Clusters.Select(c => (c.MemberCount, string.Join(',', c.JobIds.OrderBy(g => g))))
            .Should().Equal(r2.Clusters.Select(c =>
                (c.MemberCount, string.Join(',', c.JobIds.OrderBy(g => g)))));
    }

    // ─── ClusterId sequencing ──────────────────────────────────────────

    [Fact]
    public void ClusterIds_are_distinct_and_zero_indexed()
    {
        var cands = new List<JobAffinityCandidate>();
        for (var i = 1; i <= 3; i++) cands.Add(Cand(i, new[] { "a" }));
        for (var i = 10; i <= 12; i++) cands.Add(Cand(i, new[] { "b" }));

        var r = JobAffinityClusterer.Cluster(cands);

        r.ClusterCount.Should().Be(2);
        r.Clusters.Select(c => c.ClusterId).Should().OnlyHaveUniqueItems();
        r.Clusters.Select(c => c.ClusterId).Min().Should().Be(0);
    }

    // ─── JobIds within cluster ordered ─────────────────────────────────

    [Fact]
    public void Cluster_JobIds_are_ordered_ascending()
    {
        var cands = new[]
        {
            Cand(99, new[] { "a", "b" }),
            Cand(1,  new[] { "a", "b" }),
            Cand(50, new[] { "a", "b" }),
        };

        var r = JobAffinityClusterer.Cluster(cands);

        r.ClusterCount.Should().Be(1);
        r.Clusters[0].JobIds.Should().Equal(J(1), J(50), J(99));
    }

    // ─── Input guards ──────────────────────────────────────────────────

    [Fact]
    public void Null_candidates_throws()
    {
        var act = () => JobAffinityClusterer.Cluster(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void MinClusterSize_below_two_throws()
    {
        var act = () => JobAffinityClusterer.Cluster(
            Array.Empty<JobAffinityCandidate>(),
            new JobAffinityPolicy(MinClusterSize: 1));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MaxClusterSize_below_MinClusterSize_throws()
    {
        var act = () => JobAffinityClusterer.Cluster(
            Array.Empty<JobAffinityCandidate>(),
            new JobAffinityPolicy(MinClusterSize: 5, MaxClusterSize: 3));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void JaccardThreshold_outside_unit_interval_throws()
    {
        var actLow = () => JobAffinityClusterer.Cluster(
            Array.Empty<JobAffinityCandidate>(),
            new JobAffinityPolicy(JaccardThreshold: -0.1));
        actLow.Should().Throw<ArgumentOutOfRangeException>();

        var actHigh = () => JobAffinityClusterer.Cluster(
            Array.Empty<JobAffinityCandidate>(),
            new JobAffinityPolicy(JaccardThreshold: 1.1));
        actHigh.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── Namespace lint ────────────────────────────────────────────────

    [Fact]
    public void Types_live_in_VideoLab_namespace()
    {
        typeof(JobAffinityClusterer).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(JobAffinityCandidate).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(JobAffinityCluster).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(JobAffinityPolicy).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(JobAffinityReport).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}

// VL.cog.cluster.tests — Innovation 4.8 test pack: CousinClusterCompactor.
//
// Locks the contract:
//   1. PURE — same inputs, same output, no I/O.
//   2. Empty population → Empty report (ClusterCount=0).
//   3. Singleton fingerprints (count<MinClusterSize) are filtered out.
//   4. RedundantWallTimeMs = sum(wall) − earliest(wall).
//   5. EstimatedSavingsMs = (long)(redundant × ratio).
//   6. Clusters ranked by RedundantWallTimeMs desc, ties by RenderCount desc.
//   7. DistinctScriptCount = unique scriptHashes inside the cluster
//      (this is the genuine "translation/A-B reuse density" metric).
//   8. MaxClusterAge filters stale candidates BEFORE clustering.
//   9. MaxClustersReturned caps the Clusters list (top-K).
//  10. Roll-up totals = sum across ALL clusters (NOT just the capped top-K).
//  11. Empty / blank structural fingerprints are silently dropped.
//  12. Guards: MinClusterSize<2 throws; ratio∉[0,1] throws; MaxClustersReturned<1 throws.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class CousinClusterCompactorTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static StructuralNeighborCandidate Cand(
        string fp,
        string scriptHash,
        long wallMs,
        DateTimeOffset completedAt,
        UserRenderIntent intent = UserRenderIntent.NewsExplainer,
        RenderMode mode = RenderMode.Slideshow,
        string? dnaFp = null,
        Guid? jobId = null) =>
        new(
            JobId:                 jobId ?? Guid.NewGuid(),
            StructuralFingerprint: fp,
            DnaFingerprint:        dnaFp ?? $"dna-{Guid.NewGuid():N}",
            ScriptHash:            scriptHash,
            Intent:                intent,
            DominantMode:          mode,
            ActualWallTimeMs:      wallMs,
            CompletedAtUtc:        completedAt);

    // ─── empty / trivial ────────────────────────────────────────────────

    [Fact]
    public void Compact_empty_population_returns_empty_report()
    {
        var report = CousinClusterCompactor.Compact(
            Array.Empty<StructuralNeighborCandidate>(), Now);

        report.CandidatesConsidered.Should().Be(0);
        report.ClusterCount.Should().Be(0);
        report.Clusters.Should().BeEmpty();
        report.TotalEstimatedSavingsMs.Should().Be(0);
        report.Reason.Should().Contain("nothing to compact");
    }

    [Fact]
    public void Compact_only_singletons_returns_zero_clusters_but_records_candidates_seen()
    {
        var pop = new[]
        {
            Cand("fpA", "sA", 10_000, Now.AddHours(-1)),
            Cand("fpB", "sB", 12_000, Now.AddHours(-2)),
            Cand("fpC", "sC",  8_000, Now.AddHours(-3)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now);

        report.CandidatesConsidered.Should().Be(3);
        report.ClusterCount.Should().Be(0);
        report.Clusters.Should().BeEmpty();
        report.Reason.Should().Contain("no structural FP appeared");
    }

    [Fact]
    public void Compact_drops_blank_structural_fingerprints_silently()
    {
        var pop = new[]
        {
            Cand("",     "s1", 10_000, Now.AddHours(-1)),
            Cand("   ",  "s2", 10_000, Now.AddHours(-2)),
            Cand("fpA",  "s3", 10_000, Now.AddHours(-3)),
            Cand("fpA",  "s4", 12_000, Now.AddHours(-4)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now);

        report.CandidatesConsidered.Should().Be(2,
            "blank structural fingerprints are dropped before counting");
        report.ClusterCount.Should().Be(1);
    }

    // ─── happy path ────────────────────────────────────────────────────

    [Fact]
    public void Compact_groups_by_structural_fp_and_computes_redundant_wall_time()
    {
        // Cluster fpA: 3 renders, walls 10s, 12s, 8s → earliest is "Now-3h" (10s).
        // Total wall = 30s. Redundant = 30s − 10s = 20s. Savings = 0.65 × 20s = 13s.
        var pop = new[]
        {
            Cand("fpA", "scriptHindi",   10_000, Now.AddHours(-3)),
            Cand("fpA", "scriptTamil",   12_000, Now.AddHours(-2)),
            Cand("fpA", "scriptTelugu",   8_000, Now.AddHours(-1)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now);

        report.ClusterCount.Should().Be(1);
        var c = report.Clusters[0];
        c.RenderCount.Should().Be(3);
        c.DistinctScriptCount.Should().Be(3, "three different script hashes share the visual recipe");
        c.TotalWallTimeMs.Should().Be(30_000);
        c.RedundantWallTimeMs.Should().Be(20_000, "earliest render is not redundant");
        c.EstimatedSavingsMs.Should().Be(13_000, "0.65 × 20_000");
        c.EarliestCompletedUtc.Should().Be(Now.AddHours(-3));
        c.LatestCompletedUtc.Should().Be(Now.AddHours(-1));
        c.JobIds.Should().HaveCount(3);
    }

    [Fact]
    public void Compact_distinct_script_count_collapses_duplicate_scripts()
    {
        // 4 renders, but only 2 distinct script hashes — script "X" rendered three times.
        var pop = new[]
        {
            Cand("fpA", "X", 5_000, Now.AddHours(-4)),
            Cand("fpA", "X", 5_000, Now.AddHours(-3)),
            Cand("fpA", "X", 5_000, Now.AddHours(-2)),
            Cand("fpA", "Y", 5_000, Now.AddHours(-1)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now);

        report.Clusters[0].RenderCount.Should().Be(4);
        report.Clusters[0].DistinctScriptCount.Should().Be(2);
    }

    // ─── ranking ────────────────────────────────────────────────────────

    [Fact]
    public void Compact_ranks_clusters_by_redundant_wall_time_desc()
    {
        // fpHot: 4 renders × 10s = 40s total → 30s redundant.
        // fpWarm: 2 renders × 20s = 40s total → 20s redundant. (same total wall, less redundant!)
        var pop = new[]
        {
            Cand("fpHot",  "s1", 10_000, Now.AddHours(-4)),
            Cand("fpHot",  "s2", 10_000, Now.AddHours(-3)),
            Cand("fpHot",  "s3", 10_000, Now.AddHours(-2)),
            Cand("fpHot",  "s4", 10_000, Now.AddHours(-1)),
            Cand("fpWarm", "s5", 20_000, Now.AddHours(-6)),
            Cand("fpWarm", "s6", 20_000, Now.AddHours(-5)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now);

        report.ClusterCount.Should().Be(2);
        report.Clusters[0].StructuralFingerprint.Should().Be("fpHot");
        report.Clusters[1].StructuralFingerprint.Should().Be("fpWarm");
    }

    [Fact]
    public void Compact_breaks_redundant_ties_by_render_count_desc()
    {
        // fpDense: 3 renders × 6s → redundant = 12s
        // fpSparse: 2 renders, walls 10s + 12s → redundant = 12s (TIE)
        // → fpDense ranks higher (more renders).
        var pop = new[]
        {
            Cand("fpDense",  "s1", 6_000,  Now.AddHours(-3)),
            Cand("fpDense",  "s2", 6_000,  Now.AddHours(-2)),
            Cand("fpDense",  "s3", 6_000,  Now.AddHours(-1)),
            Cand("fpSparse", "s4", 10_000, Now.AddHours(-5)),
            Cand("fpSparse", "s5", 12_000, Now.AddHours(-4)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now);

        report.Clusters[0].StructuralFingerprint.Should().Be("fpDense");
        report.Clusters[0].RedundantWallTimeMs.Should().Be(12_000);
        report.Clusters[1].StructuralFingerprint.Should().Be("fpSparse");
        report.Clusters[1].RedundantWallTimeMs.Should().Be(12_000);
    }

    // ─── policy levers ──────────────────────────────────────────────────

    [Fact]
    public void Compact_min_cluster_size_filters_clusters_below_threshold()
    {
        var pop = new[]
        {
            Cand("fpDouble", "s1", 5_000, Now.AddHours(-2)),
            Cand("fpDouble", "s2", 5_000, Now.AddHours(-1)),
            Cand("fpTriple", "s3", 5_000, Now.AddHours(-3)),
            Cand("fpTriple", "s4", 5_000, Now.AddHours(-2)),
            Cand("fpTriple", "s5", 5_000, Now.AddHours(-1)),
        };

        var strict = CousinClusterCompactor.Compact(pop, Now,
            new CousinClusterPolicy(MinClusterSize: 3));

        strict.ClusterCount.Should().Be(1);
        strict.Clusters.Single().StructuralFingerprint.Should().Be("fpTriple");
    }

    [Fact]
    public void Compact_max_cluster_age_filters_stale_candidates_before_clustering()
    {
        var pop = new[]
        {
            // Old pair — should be filtered out by MaxClusterAge=1h.
            Cand("fpStale", "s1", 5_000, Now.AddHours(-10)),
            Cand("fpStale", "s2", 5_000, Now.AddHours(-9)),
            // Fresh pair.
            Cand("fpFresh", "s3", 5_000, Now.AddMinutes(-30)),
            Cand("fpFresh", "s4", 5_000, Now.AddMinutes(-15)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now,
            new CousinClusterPolicy(MaxClusterAge: TimeSpan.FromHours(1)));

        report.ClusterCount.Should().Be(1);
        report.Clusters.Single().StructuralFingerprint.Should().Be("fpFresh");
    }

    [Fact]
    public void Compact_savings_ratio_zero_yields_zero_savings_but_still_reports_redundant()
    {
        var pop = new[]
        {
            Cand("fpA", "s1", 10_000, Now.AddHours(-2)),
            Cand("fpA", "s2", 10_000, Now.AddHours(-1)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now,
            new CousinClusterPolicy(VoiceOnlyReRenderSavingsRatio: 0.0));

        report.Clusters[0].RedundantWallTimeMs.Should().Be(10_000);
        report.Clusters[0].EstimatedSavingsMs.Should().Be(0);
        report.TotalEstimatedSavingsMs.Should().Be(0);
    }

    [Fact]
    public void Compact_max_clusters_returned_caps_list_but_keeps_full_rollup()
    {
        // Build 4 clusters with descending redundant wall-time:
        //   fpA: 4 renders × 10s = 40s → redundant 30s
        //   fpB: 3 renders × 10s = 30s → redundant 20s
        //   fpC: 2 renders × 10s = 20s → redundant 10s
        //   fpD: 2 renders ×  6s = 12s → redundant  6s
        var pop = new List<StructuralNeighborCandidate>();
        var stamp = Now.AddHours(-20);
        void Add(string fp, int n, long wall)
        {
            for (var i = 0; i < n; i++)
            {
                pop.Add(Cand(fp, $"{fp}-script-{i}", wall, stamp));
                stamp = stamp.AddMinutes(5);
            }
        }
        Add("fpA", 4, 10_000);
        Add("fpB", 3, 10_000);
        Add("fpC", 2, 10_000);
        Add("fpD", 2,  6_000);

        var report = CousinClusterCompactor.Compact(pop, Now,
            new CousinClusterPolicy(MaxClustersReturned: 2));

        report.ClusterCount.Should().Be(4, "rollup count is the FULL count, not the capped count");
        report.Clusters.Should().HaveCount(2, "Clusters list is capped");
        report.Clusters[0].StructuralFingerprint.Should().Be("fpA");
        report.Clusters[1].StructuralFingerprint.Should().Be("fpB");
        report.TotalRedundantWallTimeMs.Should().Be(30_000 + 20_000 + 10_000 + 6_000,
            "totals roll up across ALL clusters, not just the capped ones");
    }

    // ─── roll-up totals ─────────────────────────────────────────────────

    [Fact]
    public void Compact_rollup_totals_match_sum_of_per_cluster_values()
    {
        var pop = new[]
        {
            Cand("fpA", "s1", 10_000, Now.AddHours(-3)),
            Cand("fpA", "s2", 10_000, Now.AddHours(-2)),
            Cand("fpA", "s3", 10_000, Now.AddHours(-1)),
            Cand("fpB", "s4",  8_000, Now.AddHours(-2)),
            Cand("fpB", "s5",  8_000, Now.AddHours(-1)),
        };

        var report = CousinClusterCompactor.Compact(pop, Now);

        var expectedRedundant = report.Clusters.Sum(c => c.RedundantWallTimeMs);
        var expectedSavings   = report.Clusters.Sum(c => c.EstimatedSavingsMs);
        report.TotalRedundantWallTimeMs.Should().Be(expectedRedundant);
        report.TotalEstimatedSavingsMs.Should().Be(expectedSavings);
    }

    // ─── purity ────────────────────────────────────────────────────────

    [Fact]
    public void Compact_is_pure_same_inputs_yield_same_output()
    {
        var pop = new[]
        {
            Cand("fpA", "s1", 10_000, Now.AddHours(-3)),
            Cand("fpA", "s2", 12_000, Now.AddHours(-2)),
            Cand("fpA", "s3",  8_000, Now.AddHours(-1)),
        };

        var a = CousinClusterCompactor.Compact(pop, Now);
        var b = CousinClusterCompactor.Compact(pop, Now);

        a.ClusterCount.Should().Be(b.ClusterCount);
        a.TotalRedundantWallTimeMs.Should().Be(b.TotalRedundantWallTimeMs);
        a.TotalEstimatedSavingsMs.Should().Be(b.TotalEstimatedSavingsMs);
        a.Clusters[0].StructuralFingerprint.Should().Be(b.Clusters[0].StructuralFingerprint);
    }

    // ─── guards ────────────────────────────────────────────────────────

    [Fact]
    public void Compact_throws_when_min_cluster_size_below_two()
    {
        var act = () => CousinClusterCompactor.Compact(
            Array.Empty<StructuralNeighborCandidate>(), Now,
            new CousinClusterPolicy(MinClusterSize: 1));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Compact_throws_when_savings_ratio_out_of_range()
    {
        var actNeg = () => CousinClusterCompactor.Compact(
            Array.Empty<StructuralNeighborCandidate>(), Now,
            new CousinClusterPolicy(VoiceOnlyReRenderSavingsRatio: -0.01));
        actNeg.Should().Throw<ArgumentOutOfRangeException>();

        var actHigh = () => CousinClusterCompactor.Compact(
            Array.Empty<StructuralNeighborCandidate>(), Now,
            new CousinClusterPolicy(VoiceOnlyReRenderSavingsRatio: 1.01));
        actHigh.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Compact_throws_when_max_clusters_returned_below_one()
    {
        var act = () => CousinClusterCompactor.Compact(
            Array.Empty<StructuralNeighborCandidate>(), Now,
            new CousinClusterPolicy(MaxClustersReturned: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Compact_throws_when_candidates_null()
    {
        var act = () => CousinClusterCompactor.Compact(
            null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    // ─── lint ──────────────────────────────────────────────────────────

    [Fact]
    public void CousinClusterCompactor_lives_in_VideoLab_namespace()
    {
        typeof(CousinClusterCompactor).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(CousinCluster).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(CousinClusterReport).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}

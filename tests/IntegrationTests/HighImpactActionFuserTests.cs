// VL.cog.impact.tests — Innovation 5.1 test pack: HighImpactActionFuser.
//
// Locks the contract:
//   1. PURE — same inputs → same output.
//   2. Empty cluster + upgrade input → Empty report.
//   3. Cluster impact = min(savings, sat) / sat.
//   4. Upgrade impact = strength (already [0,1]).
//   5. Saturation knob caps any single cluster from drowning others.
//   6. Axis weights bias ranking; default = equal.
//   7. Zero-impact rows (savings=0, strength=0) are dropped.
//   8. RANKING — weighted impact desc; ties → Kind asc; ties → Subject asc.
//   9. Raw values preserved on the action — UI shows native units.
//  10. MaxActionsReturned caps the list; ActionCount = full count.
//  11. Guards: null inputs / saturation≤0 / weights≤0 / max<1 throw.

using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class HighImpactActionFuserTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static CousinCluster Cluster(
        string fp,
        long savingsMs,
        int renderCount = 3,
        int distinctScripts = 2) =>
        new(
            StructuralFingerprint: fp,
            RenderCount:           renderCount,
            DistinctScriptCount:   distinctScripts,
            Intent:                UserRenderIntent.NewsExplainer,
            DominantMode:          RenderMode.Slideshow,
            TotalWallTimeMs:       savingsMs * 2,
            RedundantWallTimeMs:   savingsMs,
            EstimatedSavingsMs:    savingsMs,
            EarliestCompletedUtc:  Now.AddDays(-1),
            LatestCompletedUtc:    Now,
            JobIds:                Array.Empty<Guid>());

    private static MediaFormUpgradeRecommendation Upgrade(
        string identity,
        double strength,
        int distinctJobs = 12) =>
        new(
            Role:              "character",
            Identity:          identity,
            FromForm:          AssetMediaForm.Image,
            ToForm:            AssetMediaForm.Model3D,
            DistinctJobCount:  distinctJobs,
            TotalAppearances:  distinctJobs,
            DominantFormShare: 0.9,
            Strength:          strength,
            Reason:            $"upgrade {identity}");

    // ─── empty / trivial ──────────────────────────────────────────────

    [Fact]
    public void Fuse_empty_inputs_returns_empty_report()
    {
        var r = HighImpactActionFuser.Fuse(
            Array.Empty<CousinCluster>(),
            Array.Empty<MediaFormUpgradeRecommendation>());

        r.ClustersConsidered.Should().Be(0);
        r.UpgradesConsidered.Should().Be(0);
        r.ActionCount.Should().Be(0);
        r.Actions.Should().BeEmpty();
        r.Reason.Should().Contain("nothing to fuse");
    }

    [Fact]
    public void Fuse_drops_zero_impact_rows()
    {
        var r = HighImpactActionFuser.Fuse(
            new[] { Cluster("fpZero", savingsMs: 0) },
            new[] { Upgrade("zero",   strength:  0) });

        r.ClustersConsidered.Should().Be(1);
        r.UpgradesConsidered.Should().Be(1);
        r.ActionCount.Should().Be(0);
        r.Reason.Should().Contain("none had positive impact");
    }

    // ─── normalisation ────────────────────────────────────────────────

    [Fact]
    public void Fuse_cluster_impact_is_savings_over_saturation()
    {
        // saturation = 1h = 3_600_000ms; savings = 900_000ms (15min) → impact = 0.25
        var r = HighImpactActionFuser.Fuse(
            new[] { Cluster("fpA", savingsMs: 900_000) },
            Array.Empty<MediaFormUpgradeRecommendation>());

        r.ActionCount.Should().Be(1);
        var a = r.Actions[0];
        a.Kind.Should().Be(HighImpactActionKind.PromoteClusterToVoiceOnly);
        a.ImpactScore.Should().BeApproximately(0.25, 1e-9);
        a.WeightedImpactScore.Should().BeApproximately(0.25, 1e-9);
        a.RawClusterSavingsMs.Should().Be(900_000);
        a.RawUpgradeStrength.Should().BeNull();
    }

    [Fact]
    public void Fuse_cluster_impact_saturates_at_one()
    {
        // raw = 47h savings, but saturation = 1h → impact = 1.0
        var r = HighImpactActionFuser.Fuse(
            new[] { Cluster("fpHuge", savingsMs: 47L * 3_600_000) },
            Array.Empty<MediaFormUpgradeRecommendation>());

        r.Actions[0].ImpactScore.Should().BeApproximately(1.0, 1e-9);
        r.Actions[0].RawClusterSavingsMs.Should().Be(47L * 3_600_000,
            "raw value preserved even when normalised value saturates");
    }

    [Fact]
    public void Fuse_upgrade_impact_equals_strength()
    {
        var r = HighImpactActionFuser.Fuse(
            Array.Empty<CousinCluster>(),
            new[] { Upgrade("priest", strength: 0.85) });

        r.Actions[0].Kind.Should().Be(HighImpactActionKind.UpgradeIngredientMediaForm);
        r.Actions[0].ImpactScore.Should().BeApproximately(0.85, 1e-9);
        r.Actions[0].WeightedImpactScore.Should().BeApproximately(0.85, 1e-9);
        r.Actions[0].RawUpgradeStrength.Should().BeApproximately(0.85, 1e-9);
        r.Actions[0].RawClusterSavingsMs.Should().BeNull();
    }

    [Fact]
    public void Fuse_custom_saturation_changes_normalisation()
    {
        // 30min savings vs 15min saturation → impact = 2.0 → clamped to 1.0
        var r = HighImpactActionFuser.Fuse(
            new[] { Cluster("fpA", savingsMs: 30 * 60_000) },
            Array.Empty<MediaFormUpgradeRecommendation>(),
            new HighImpactFuserPolicy(ImpactSaturationMs: 15 * 60_000));

        r.Actions[0].ImpactScore.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── ranking + fusion ────────────────────────────────────────────

    [Fact]
    public void Fuse_ranks_by_weighted_impact_desc_across_axes()
    {
        // Cluster-1: 30min savings → impact 0.5
        // Upgrade-1: strength 0.85 → impact 0.85
        // Cluster-2: 60min savings → impact 1.0
        // → expected order: Cluster-2, Upgrade-1, Cluster-1
        var r = HighImpactActionFuser.Fuse(
            new[]
            {
                Cluster("fpC1", savingsMs: 30 * 60_000),
                Cluster("fpC2", savingsMs: 60 * 60_000),
            },
            new[] { Upgrade("priest", strength: 0.85) });

        r.ActionCount.Should().Be(3);
        r.Actions[0].Subject.Should().Be("fpC2");
        r.Actions[1].Subject.Should().Be("character/priest");
        r.Actions[2].Subject.Should().Be("fpC1");
    }

    [Fact]
    public void Fuse_axis_weights_bias_ranking()
    {
        // Cluster: 30min savings → impact 0.5
        // Upgrade: strength 0.6 → impact 0.6
        // Default weights: Upgrade wins (0.6 > 0.5).
        // With ClusterWeight=2.0: Cluster weighted = 1.0, Upgrade weighted = 0.6 → Cluster wins.
        var clusters = new[] { Cluster("fpC", savingsMs: 30 * 60_000) };
        var upgrades = new[] { Upgrade("priest", strength: 0.6) };

        var equal = HighImpactActionFuser.Fuse(clusters, upgrades);
        equal.Actions[0].Kind.Should().Be(HighImpactActionKind.UpgradeIngredientMediaForm);

        var clusterBias = HighImpactActionFuser.Fuse(clusters, upgrades,
            new HighImpactFuserPolicy(Weights: new ImpactWeights(ClusterWeight: 2.0)));
        clusterBias.Actions[0].Kind.Should().Be(HighImpactActionKind.PromoteClusterToVoiceOnly);
    }

    [Fact]
    public void Fuse_breaks_ties_with_kind_first_then_subject()
    {
        // Two equally weighted actions: cluster impact 0.5 + upgrade impact 0.5 → tie.
        // Kind ordering: Cluster (0) < Upgrade (1) → cluster wins.
        var r = HighImpactActionFuser.Fuse(
            new[] { Cluster("fpC", savingsMs: 30 * 60_000) },
            new[] { Upgrade("priest", strength: 0.5) });

        r.Actions[0].Kind.Should().Be(HighImpactActionKind.PromoteClusterToVoiceOnly);
        r.Actions[1].Kind.Should().Be(HighImpactActionKind.UpgradeIngredientMediaForm);
    }

    [Fact]
    public void Fuse_breaks_subject_ties_alphabetically_within_kind()
    {
        var r = HighImpactActionFuser.Fuse(
            new[]
            {
                Cluster("fpZ", savingsMs: 30 * 60_000),
                Cluster("fpA", savingsMs: 30 * 60_000),
                Cluster("fpM", savingsMs: 30 * 60_000),
            },
            Array.Empty<MediaFormUpgradeRecommendation>());

        r.Actions[0].Subject.Should().Be("fpA");
        r.Actions[1].Subject.Should().Be("fpM");
        r.Actions[2].Subject.Should().Be("fpZ");
    }

    [Fact]
    public void Fuse_max_actions_returned_caps_list_but_keeps_full_count()
    {
        var r = HighImpactActionFuser.Fuse(
            new[]
            {
                Cluster("fpA", savingsMs: 60 * 60_000),
                Cluster("fpB", savingsMs: 50 * 60_000),
                Cluster("fpC", savingsMs: 40 * 60_000),
                Cluster("fpD", savingsMs: 30 * 60_000),
            },
            Array.Empty<MediaFormUpgradeRecommendation>(),
            new HighImpactFuserPolicy(MaxActionsReturned: 2));

        r.ActionCount.Should().Be(4);
        r.Actions.Should().HaveCount(2);
        r.Actions[0].Subject.Should().Be("fpA");
        r.Actions[1].Subject.Should().Be("fpB");
    }

    // ─── purity ───────────────────────────────────────────────────────

    [Fact]
    public void Fuse_is_pure_same_inputs_yield_same_output()
    {
        var clusters = new[] { Cluster("fpA", savingsMs: 30 * 60_000) };
        var upgrades = new[] { Upgrade("priest", strength: 0.85) };

        var a = HighImpactActionFuser.Fuse(clusters, upgrades);
        var b = HighImpactActionFuser.Fuse(clusters, upgrades);

        a.ActionCount.Should().Be(b.ActionCount);
        a.Actions[0].Subject.Should().Be(b.Actions[0].Subject);
        a.Actions[0].WeightedImpactScore.Should().Be(b.Actions[0].WeightedImpactScore);
    }

    // ─── guards ───────────────────────────────────────────────────────

    [Fact]
    public void Fuse_throws_when_clusters_null()
    {
        var act = () => HighImpactActionFuser.Fuse(
            null!, Array.Empty<MediaFormUpgradeRecommendation>());
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Fuse_throws_when_upgrades_null()
    {
        var act = () => HighImpactActionFuser.Fuse(
            Array.Empty<CousinCluster>(), null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Fuse_throws_when_saturation_not_positive()
    {
        var act = () => HighImpactActionFuser.Fuse(
            Array.Empty<CousinCluster>(),
            Array.Empty<MediaFormUpgradeRecommendation>(),
            new HighImpactFuserPolicy(ImpactSaturationMs: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Fuse_throws_when_max_actions_below_one()
    {
        var act = () => HighImpactActionFuser.Fuse(
            Array.Empty<CousinCluster>(),
            Array.Empty<MediaFormUpgradeRecommendation>(),
            new HighImpactFuserPolicy(MaxActionsReturned: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Fuse_throws_when_weights_not_positive()
    {
        var act = () => HighImpactActionFuser.Fuse(
            Array.Empty<CousinCluster>(),
            Array.Empty<MediaFormUpgradeRecommendation>(),
            new HighImpactFuserPolicy(Weights: new ImpactWeights(ClusterWeight: 0)));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── lint ─────────────────────────────────────────────────────────

    [Fact]
    public void HighImpactActionFuser_lives_in_VideoLab_namespace()
    {
        typeof(HighImpactActionFuser).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(HighImpactAction).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(HighImpactReport).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(HighImpactActionKind).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}

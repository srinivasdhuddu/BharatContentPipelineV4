// Bharat Cinema OS · Tier 3.5 · CEE lock gate. 14 facts.

namespace StackDiscipline.Tier35CeeLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cee.V1;
using Xunit;

public sealed class CeeStepperLockGate
{
    public const string Ns      = "cinema.metaphysics.cee.lock";
    public const string EnvFlag = "RUN_CEE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static TensionState Zero(string region) => new(region, 0, 0, 0, 0);
    private static TensionDelta D3(double a, double b, double c) => new(a, b, c);

    private static InevitabilityThresholdManifest BuildManifest()
    {
        var thresholds = new List<InevitabilityThreshold>
        {
            new(CeeArchetypeId.Riot,      1, 1.5),
            new(CeeArchetypeId.Silence,   2, 2.0),
            new(CeeArchetypeId.Migration, 3, 2.5),
        };
        return InevitabilityManifestSigner.Mint(thresholds, D, E, N);
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_CEE_1_schema_tags_pinned()
    {
        TensionState                  .SchemaTag.Should().Be("cinema.metaphysics.cee.tension-state.v1",       Reason("state-schema-drift"));
        TensionDelta                  .SchemaTag.Should().Be("cinema.metaphysics.cee.tension-delta.v1",       Reason("delta-schema-drift"));
        InevitabilityThreshold        .SchemaTag.Should().Be("cinema.metaphysics.cee.threshold.v1",           Reason("thr-schema-drift"));
        InevitabilityThresholdManifest.SchemaTag.Should().Be("cinema.metaphysics.cee.threshold-manifest.v1",  Reason("mfst-schema-drift"));
        InevitableBeatProposal        .SchemaTag.Should().Be("cinema.metaphysics.cee.proposal.v1",            Reason("prop-schema-drift"));
    }

    [Fact]
    public void G_CEE_2_canon_invariants_pinned()
    {
        TensionState.ScalarMin                            .Should().Be(0.0, Reason("scalar-min"));
        TensionState.ScalarMax                            .Should().Be(1.0, Reason("scalar-max"));
        TensionDelta.DeltaAbsCeiling                      .Should().Be(1.0, Reason("delta-ceiling"));
        InevitabilityThreshold.CutoffMin                  .Should().Be(0.0, Reason("cutoff-min"));
        InevitabilityThreshold.CutoffMax                  .Should().Be(3.0, Reason("cutoff-max"));
        InevitabilityThresholdManifest.LockedArchetypeCount.Should().Be(6,  Reason("archetype-count"));
        ((int)CeeArchetypeId.Riot)     .Should().Be(1, Reason("riot-ordinal"));
        ((int)CeeArchetypeId.Sacrifice).Should().Be(6, Reason("sacrifice-ordinal"));
    }

    [Fact]
    public void G_CEE_3_namespaces_pinned()
    {
        CeeStepper                       .Ns.Should().Be("cinema.metaphysics.cee.stepper",  Reason("stepper-ns"));
        InevitabilityManifestSigner      .Ns.Should().Be("cinema.metaphysics.cee.manifest", Reason("mfst-ns"));
        InevitableBeatProposalSigner     .Ns.Should().Be("cinema.metaphysics.cee.proposal", Reason("prop-ns"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_CEE_4_step_clamps_above_one_per_channel()
    {
        if (!Active) return;
        var pre  = new TensionState("r", 0, 0.9, 0.9, 0.9);
        var post = CeeStepper.Step(pre, D3(0.5, 0.5, 0.5), 1);
        post.SuppressedTruth        .Should().Be(1.0, Reason("clamp-st"));
        post.UnresolvedContradiction.Should().Be(1.0, Reason("clamp-uc"));
        post.EmotionalDebt          .Should().Be(1.0, Reason("clamp-ed"));
    }

    [Fact]
    public void G_CEE_5_tension_monotone_under_positive_deltas()
    {
        if (!Active) return;
        var s0 = Zero("r");
        var s1 = CeeStepper.Step(s0, D3(0.2, 0.1, 0.3), 1);
        var s2 = CeeStepper.Step(s1, D3(0.1, 0.2, 0.1), 2);
        s1.Total().Should().BeGreaterThan(s0.Total(), Reason("not-monotone-1"));
        s2.Total().Should().BeGreaterThan(s1.Total(), Reason("not-monotone-2"));
    }

    [Fact]
    public void G_CEE_6_step_determinism()
    {
        if (!Active) return;
        var pre = new TensionState("r", 0, 0.2, 0.3, 0.4);
        var a   = CeeStepper.Step(pre, D3(0.1, 0.1, 0.1), 1);
        var b   = CeeStepper.Step(pre, D3(0.1, 0.1, 0.1), 1);
        a.Should().Be(b, Reason("nondeterministic"));
    }

    [Fact]
    public void G_CEE_7_non_monotonic_timestamp_throws()
    {
        if (!Active) return;
        var pre = new TensionState("r", 5, 0.1, 0.1, 0.1);
        Action act = () => CeeStepper.Step(pre, D3(0.1, 0.1, 0.1), 3);
        act.Should().Throw<InvalidOperationException>(Reason("non-monotonic-accepted"));
    }

    [Fact]
    public void G_CEE_8_delta_over_ceiling_throws()
    {
        if (!Active) return;
        Action act = () => CeeStepper.Step(Zero("r"), D3(1.5, 0, 0), 1);
        act.Should().Throw<InvalidOperationException>(Reason("delta-over-ceiling-accepted"));
    }

    [Fact]
    public void G_CEE_9_probe_below_threshold_returns_null()
    {
        if (!Active) return;
        var m = BuildManifest();
        var s = new TensionState("r", 1, 0.4, 0.4, 0.4);  // total=1.2 < 1.5 cutoff
        var p = CeeStepper.Probe(s, m, D, E, N);
        p.Should().BeNull(Reason("below-threshold-triggered"));
    }

    [Fact]
    public void G_CEE_10_probe_above_threshold_triggers_lowest_ordinal()
    {
        if (!Active) return;
        var m = BuildManifest();
        var s = new TensionState("r", 1, 0.6, 0.6, 0.6);  // total=1.8 → above Riot(1.5) but below Silence(2.0)
        var p = CeeStepper.Probe(s, m, D, E, N);
        p.Should().NotBeNull(Reason("above-threshold-no-trigger"));
        p!.Archetype.Should().Be(CeeArchetypeId.Riot, Reason("wrong-archetype-triggered"));
        InevitableBeatProposalSigner.Verify(p, E, N).Should().BeTrue(Reason("proposal-verify-rejected"));
    }

    [Fact]
    public void G_CEE_11_manifest_mint_verify_round_trip()
    {
        if (!Active) return;
        var m = BuildManifest();
        InevitabilityManifestSigner.Verify(m, E, N).Should().BeTrue(Reason("manifest-verify-rejected"));
        m.ContentIdBlake2b.Length.Should().Be(64, Reason("manifest-cid-length"));
    }

    [Fact]
    public void G_CEE_12_tampered_manifest_fails_verify()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var bad = m with { Thresholds = new List<InevitabilityThreshold>
        {
            new(CeeArchetypeId.Riot,      1, 0.1),  // dropped from 1.5 → 0.1
            new(CeeArchetypeId.Silence,   2, 2.0),
            new(CeeArchetypeId.Migration, 3, 2.5),
        }};
        InevitabilityManifestSigner.Verify(bad, E, N).Should().BeFalse(Reason("tampered-manifest-accepted"));
    }

    [Fact]
    public void G_CEE_13_proposal_tension_forgery_fails_verify()
    {
        if (!Active) return;
        var m = BuildManifest();
        var s = new TensionState("r", 1, 0.6, 0.6, 0.6);
        var p = CeeStepper.Probe(s, m, D, E, N)!;
        var bad = p with { TensionAtTrigger = 99.0 };  // tamper recorded tension
        InevitableBeatProposalSigner.Verify(bad, E, N).Should().BeFalse(Reason("proposal-forgery-accepted"));
    }

    [Fact]
    public void G_CEE_14_proposal_below_threshold_throws_at_mint()
    {
        if (!Active) return;
        var s = new TensionState("r", 1, 0.1, 0.1, 0.1);  // total=0.3
        var t = new InevitabilityThreshold(CeeArchetypeId.Riot, 1, 1.5);
        Action act = () => InevitableBeatProposalSigner.Mint(s, t, "deadbeef", D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("sub-threshold-proposal-accepted"));
    }
}

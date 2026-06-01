// Bharat Cinema OS · N9 sub-step N9.8 · KaranaVerbLockGate.
//
// 12 facts G-N9-1..G-N9-12. Charter RSA D=2753, E=17, N=3233.
// Env flag RUN_N9_LOCK=1. Family audit signal cinema.kvl|verb-violation.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Kvl.V1.Library;
using Xunit;

namespace StackDiscipline.N9;

public sealed class KaranaVerbLockGate
{
    private const string EnvFlag = "RUN_N9_LOCK";
    private const string Ns      = "n9.kvl.verb.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ---- helpers ----------------------------------------------------------

    private static IReadOnlyList<KaranaVerbTemplate> EightTemplates(int durationMax = 4000)
    {
        var list = new List<KaranaVerbTemplate>();
        foreach (var v in KaranaVerbCatalogue.Implemented)
        {
            list.Add(new KaranaVerbTemplate(
                VerbId:               v,
                IntensityMinBp:       0,
                IntensityMaxBp:       10000,
                DurationMinMilli:     200,
                DurationMaxMilli:     durationMax,
                BlendshapeCount:      5,
                SkeletonChannelCount: 10,
                CulturalLane:         "lane-classical"));
        }
        return list;
    }

    private static KaranaVerbManifest SignedManifest(int durationMax = 4000)
    {
        var m = KaranaVerbManifestSigner.Assemble(EightTemplates(durationMax));
        return KaranaVerbManifestSigner.Sign(m, D, E, N);
    }

    private static CharacterProportions SignedProportions(IReadOnlyList<string>? permitted = null)
    {
        permitted ??= KaranaVerbCatalogue.Implemented;
        var p = CharacterProportionsSigner.Assemble("{\"height\":175}", permitted);
        return CharacterProportionsSigner.Sign(p, D, E, N);
    }

    private static PoseTrackBundle BakeAndSign(
        KaranaVerbManifest m, CharacterProportions p, string verbId,
        int intensityBp = 5000, int durationMilli = 1000, long seed = 4242L,
        string sceneNodeId = "scene-node-001")
    {
        var b = KaranaVerbBaker.Bake(m, p, verbId, intensityBp, durationMilli, sceneNodeId, seed);
        return PoseTrackBundleSigner.Sign(b, D, E, N);
    }

    // ---- G-N9-1 (ungated) pins -------------------------------------------

    [Fact]
    public void G_N9_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N9_LOCK");
        Ns.Should().Be("n9.kvl.verb.lock");
        KaranaVerbManifest.SchemaTag.Should().Be("cinema.kvl.manifest.v1");
        CharacterProportions.SchemaTag.Should().Be("cinema.kvl.proportions.v1");
        PoseTrackBundle.SchemaTag.Should().Be("cinema.kvl.posetrack.v1");
        KaranaVerbManifestSigner.Ns.Should().Be("cinema.kvl.manifest");
        CharacterProportionsSigner.Ns.Should().Be("cinema.kvl.proportions");
        PoseTrackBundleSigner.Ns.Should().Be("cinema.kvl.posetrack");
        KaranaVerbBaker.Ns.Should().Be("cinema.kvl");
        KaranaVerbGate.Ns.Should().Be("cinema.kvl.verb.gate");
        KaranaVerbGate.FamilyNs.Should().Be("cinema.kvl");
        KaranaVerbGate.AuditDetail.Should().Be("verb-violation");
        KaranaVerbBaker.PoseHz.Should().Be(60);
        KaranaVerbCatalogue.Catalogue.Count.Should().Be(108);
        KaranaVerbCatalogue.Implemented.Count.Should().Be(8);
        KaranaVerbCatalogue.Implemented[0].Should().Be("karana-adbhuta-v0");
    }

    // ---- G-N9-2 manifest roundtrip ---------------------------------------

    [Fact]
    public void G_N9_2_manifest_roundtrip()
    {
        if (!Active) return;
        var m = SignedManifest();
        KaranaVerbManifestSigner.Verify(m, E, N).Should().BeTrue();
        m.ManifestHashBlake2b.Length.Should().Be(64);
        m.TemplatesCsv.Split(';').Should().HaveCount(8);
    }

    // ---- G-N9-3 proportions roundtrip ------------------------------------

    [Fact]
    public void G_N9_3_proportions_roundtrip()
    {
        if (!Active) return;
        var p = SignedProportions();
        CharacterProportionsSigner.Verify(p, E, N).Should().BeTrue();
        p.PermittedVerbsCsv.Split(',').Should().HaveCount(8);
    }

    // ---- G-N9-4 posetrack bundle roundtrip on hand-built bundle ----------

    [Fact]
    public void G_N9_4_posetrack_bundle_roundtrip()
    {
        if (!Active) return;
        var hand = PoseTrackBundleSigner.Assemble(
            sceneNodeId:            "scene-node-001",
            manifestHashBlake2b:    new string('A', 64),
            proportionsHashBlake2b: new string('B', 64),
            verbId:                 KaranaVerbCatalogue.AdbhutaV0,
            intensityBp:            5000,
            durationMilli:          1000,
            seed:                   7L,
            stepCount:              60,
            channelCount:           15,
            poseSampleCount:        900,
            poseTrackHashBlake2b:   new string('C', 64));
        var signed = PoseTrackBundleSigner.Sign(hand, D, E, N);
        PoseTrackBundleSigner.Verify(signed, E, N).Should().BeTrue();
        signed.BundleHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N9-5 Bake binds inputs ----------------------------------------

    [Fact]
    public void G_N9_5_bake_binds_inputs()
    {
        if (!Active) return;
        var m = SignedManifest();
        var p = SignedProportions();
        var b = BakeAndSign(m, p, KaranaVerbCatalogue.HasyaV0);
        PoseTrackBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.ManifestHashBlake2b.Should().Be(m.ManifestHashBlake2b);
        b.ProportionsHashBlake2b.Should().Be(p.ProportionsHashBlake2b);
        b.VerbId.Should().Be(KaranaVerbCatalogue.HasyaV0);
        b.StepCount.Should().Be(60);
        b.ChannelCount.Should().Be(15);
        b.PoseSampleCount.Should().Be(900);
    }

    // ---- G-N9-6 determinism (G-KVL1) -------------------------------------

    [Fact]
    public void G_N9_6_determinism_same_inputs_same_hash()
    {
        if (!Active) return;
        var m  = SignedManifest();
        var p  = SignedProportions();
        var b1 = BakeAndSign(m, p, KaranaVerbCatalogue.KarunaV0);
        var b2 = BakeAndSign(m, p, KaranaVerbCatalogue.KarunaV0);
        b1.PoseTrackHashBlake2b.Should().Be(b2.PoseTrackHashBlake2b);
        b1.BundleHashBlake2b   .Should().Be(b2.BundleHashBlake2b);
        b1.SignatureHex        .Should().Be(b2.SignatureHex);
    }

    // ---- G-N9-7 counterfactual seed --------------------------------------

    [Fact]
    public void G_N9_7_counterfactual_seed_diverges()
    {
        if (!Active) return;
        var m  = SignedManifest();
        var p  = SignedProportions();
        var b1 = BakeAndSign(m, p, KaranaVerbCatalogue.RaudraV0, seed: 100L);
        var b2 = BakeAndSign(m, p, KaranaVerbCatalogue.RaudraV0, seed: 200L);
        b1.PoseTrackHashBlake2b.Should().NotBe(b2.PoseTrackHashBlake2b);
    }

    // ---- G-N9-8 counterfactual intensity ---------------------------------

    [Fact]
    public void G_N9_8_counterfactual_intensity_diverges()
    {
        if (!Active) return;
        var m  = SignedManifest();
        var p  = SignedProportions();
        var b1 = BakeAndSign(m, p, KaranaVerbCatalogue.ShantaV0, intensityBp: 4000);
        var b2 = BakeAndSign(m, p, KaranaVerbCatalogue.ShantaV0, intensityBp: 8000);
        b1.PoseTrackHashBlake2b.Should().NotBe(b2.PoseTrackHashBlake2b);
    }

    // ---- G-N9-9 non-permitted verb refused at Bake (G-KVL4) --------------

    [Fact]
    public void G_N9_9_bake_refuses_non_permitted_verb()
    {
        if (!Active) return;
        var m = SignedManifest();
        var p = SignedProportions(new[] { KaranaVerbCatalogue.AdbhutaV0 });
        Action act = () => KaranaVerbBaker.Bake(
            m, p, KaranaVerbCatalogue.HasyaV0, 5000, 1000, "scene-node-001", 1L);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.kvl|verb-not-permitted-for-character");
    }

    // ---- G-N9-10 gate refuses bundle bound to tampered manifest (G-KVL2) -

    [Fact]
    public void G_N9_10_gate_refuses_tampered_manifest_binding()
    {
        if (!Active) return;
        var m1 = SignedManifest(durationMax: 4000);
        var p  = SignedProportions();
        var b  = BakeAndSign(m1, p, KaranaVerbCatalogue.ShringaraV0);
        // Re-sign a different manifest body.
        var m2 = SignedManifest(durationMax: 5000);
        m2.ManifestHashBlake2b.Should().NotBe(m1.ManifestHashBlake2b);
        Action act = () => KaranaVerbGate.Validate(m2, p, b, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.kvl|verb-violation");
    }

    // ---- G-N9-11 gate refuses non-reproducing pose-track hash ------------

    [Fact]
    public void G_N9_11_gate_refuses_non_reproducing_hash()
    {
        if (!Active) return;
        var m = SignedManifest();
        var p = SignedProportions();
        var b = BakeAndSign(m, p, KaranaVerbCatalogue.BibhatsaV0);
        var mutated = b with { PoseTrackHashBlake2b = new string('A', 64), BundleHashBlake2b = "", SignatureHex = "" };
        var resigned = PoseTrackBundleSigner.Sign(mutated, D, E, N);
        PoseTrackBundleSigner.Verify(resigned, E, N).Should().BeTrue();
        Action act = () => KaranaVerbGate.Validate(m, p, resigned, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.kvl|verb-violation");
    }

    // ---- G-N9-12 (ungated) Charter Rule 13 ------------------------------

    [Fact]
    public void G_N9_12_charter_rule_13_no_forbidden_substrings()
    {
        var types = new[]
        {
            typeof(KaranaVerbTemplate),
            typeof(KaranaVerbManifest),
            typeof(CharacterProportions),
            typeof(PoseTrackBundle),
        };
        foreach (var t in types)
        foreach (var prop in t.GetProperties())
        {
            var name = prop.Name.ToLowerInvariant();
            name.Should().NotContain("pixel", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("video", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("frame", $"on {t.Name}.{prop.Name}");
        }
    }
}

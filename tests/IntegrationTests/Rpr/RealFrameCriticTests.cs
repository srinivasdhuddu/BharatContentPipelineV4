// Bharat Cinema OS - Epic I3 tests. RealFrameCritic.
// Wires ReflectiveCritic (Phase E) + PossibilityExplorer (Phase F)
// to a signed I2 FrameBundleReceipt. This is the test surface
// that finally retires substitution debt D9.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;
using SharedLibrary.Intelligence.Cinema.V1.Reflection;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Rpr;

[Trait("Phase", "Real-Rpr-I3-CriticOnRealFrames")]
public sealed class RealFrameCriticTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtc = "2026-05-04T12:00:00Z";
    private const string BeatId = "beat_i3";
    private const string EmbodimentId = "krishna";

    private static CinemaOsRequest SignedRequest() =>
        CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                "job_i3_critic",
                StoryCategory.T7KrishnaArjunaMythology,
                NativityLane.N13Sanskrit,
                OutputFormat.F6MythologicalRuntime,
                DimensionalStyle.Dim3DFull,
                seed: 42, utcIso: FixedUtc),
            D, E, N);

    private static EnsEmotionalTensor SignedTensor(string beatId = BeatId, double divinity = 0.7, double grief = 0.2) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(
                beatId,
                tension: 0.3, divinity: divinity, grief: grief, intimacy: 0.6,
                awe: 0.6, fear: 0.2, hope: 0.7, warPressure: 0.2),
            D, E, N);

    private static UpcPerformancePlanReceipt SignedPlan(EnsEmotionalTensor t) =>
        UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.Assemble(
                storyNodeId: "node_i3",
                nativityLane: "N13Sanskrit",
                embodimentId: EmbodimentId,
                tensor: t,
                rigCurvesHashBlake2b: new string('1', 64),
                cameraPathHashBlake2b: new string('2', 64),
                environmentHashBlake2b: new string('3', 64),
                bgmStemsHashBlake2b: new string('4', 64),
                vfxCuesHashBlake2b: new string('5', 64),
                lipsyncCurvesHashBlake2b: new string('6', 64)),
            D, E, N);

    private static FrameBundleReceipt SignedBundle(
        EnsEmotionalTensor t, byte seed = 1, int frames = 4)
    {
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(t, EmbodimentId), D, E, N);
        var erm = ErmRenderSigner.Sign(
            ErmRenderSigner.Assemble(t, "T7KrishnaArjunaMythology", "N13Sanskrit"),
            D, E, N);
        var script = RiggedArmatureBpyScript.Sign(
            RiggedArmatureBpyScript.Generate(cms, erm, frames), D, E, N);
        var frameBytes = new byte[frames][];
        for (int i = 0; i < frames; i++)
            frameBytes[i] = new byte[] { seed, (byte)i, 0x42, 0x99 };
        return EeveeNextRunner.Sign(
            EeveeNextRunner.Bundle(script, frameBytes, FrameBundleReceipt.BackendDeterministicStub),
            D, E, N);
    }

    private static (MotionGrammarReceipt motion, CinematicAttentionReceipt attention, MotifEngineReceipt motif)
        Derivers(CinemaOsRequest req, EnsEmotionalTensor t, UpcPerformancePlanReceipt plan)
    {
        var motion = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(req, t, plan, "shot_i3", EmbodimentId, ArchetypeKind.Hero),
            D, E, N);
        var att = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(req, t, plan, "shot_i3"),
            D, E, N);
        var motif = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(req, t, EmbodimentId, "Hero", seed: 11),
            D, E, N);
        return (motion, att, motif);
    }

    [Fact]
    public void AnalyseFromBundle_signs_and_verifies()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var (m, a, mo) = Derivers(req, t, plan);
        var bundle = SignedBundle(t);

        var draft = RealFrameCritic.AnalyseFromBundle(req, t, m, a, mo, bundle);
        var signed = ReflectiveCritic.Sign(draft, D, E, N);

        ReflectiveCritic.Verify(signed, E, N).Should().BeTrue();
        signed.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
        signed.FrameDigestHashBlake2b.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void AnalyseFromBundle_replay_is_byte_identical()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var (m, a, mo) = Derivers(req, t, plan);
        var bundle = SignedBundle(t);

        var a1 = ReflectiveCritic.Sign(RealFrameCritic.AnalyseFromBundle(req, t, m, a, mo, bundle), D, E, N);
        var a2 = ReflectiveCritic.Sign(RealFrameCritic.AnalyseFromBundle(req, t, m, a, mo, bundle), D, E, N);

        a1.CritiqueHashBlake2b.Should().Be(a2.CritiqueHashBlake2b);
        a1.SignatureHex.Should().Be(a2.SignatureHex);
    }

    [Fact]
    public void Different_bundle_changes_critique_digest()
    {
        // Same request/tensor/derivers, different rendered frames ->
        // different critique. This is the D9 retirement test:
        // the critic is bound to actual frame pixels, not to a
        // constant placeholder fixture.
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var (m, a, mo) = Derivers(req, t, plan);

        var bundle1 = SignedBundle(t, seed: 1);
        var bundle2 = SignedBundle(t, seed: 2);
        bundle1.FrameBytesMerkleHashBlake2b.Should().NotBe(bundle2.FrameBytesMerkleHashBlake2b);

        var c1 = ReflectiveCritic.Sign(RealFrameCritic.AnalyseFromBundle(req, t, m, a, mo, bundle1), D, E, N);
        var c2 = ReflectiveCritic.Sign(RealFrameCritic.AnalyseFromBundle(req, t, m, a, mo, bundle2), D, E, N);

        c1.FrameDigestHashBlake2b.Should().NotBe(c2.FrameDigestHashBlake2b);
        c1.CritiqueHashBlake2b.Should().NotBe(c2.CritiqueHashBlake2b);
    }

    [Fact]
    public void AnalyseFromBundle_throws_when_bundle_unsigned()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var (m, a, mo) = Derivers(req, t, plan);
        var bundle = SignedBundle(t) with { SignatureHex = "" };

        var act = () => RealFrameCritic.AnalyseFromBundle(req, t, m, a, mo, bundle);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.rpr.critic|bundle-unsigned");
    }

    [Fact]
    public void AnalyseFromBundle_throws_on_beat_mismatch()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var (m, a, mo) = Derivers(req, t, plan);
        // Build a bundle whose script targets a DIFFERENT beat.
        var otherTensor = SignedTensor("beat_other");
        var bundle = SignedBundle(otherTensor);

        var act = () => RealFrameCritic.AnalyseFromBundle(req, t, m, a, mo, bundle);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.rpr.critic|beat-mismatch*");
    }

    [Fact]
    public void ExploreFromBundle_signs_and_verifies()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var bundle = SignedBundle(t);

        var pb = RealFrameCritic.ExploreFromBundle(
            req, t, plan, bundle,
            "shot_i3", EmbodimentId, ArchetypeKind.Hero,
            motifSeed: 11, variantCount: 4, D, E, N);

        PossibilityExplorer.Verify(pb, E, N).Should().BeTrue();
        pb.VariantCount.Should().Be(4);
        pb.Variants.Length.Should().Be(4);
    }

    [Fact]
    public void ExploreFromBundle_replay_is_byte_identical()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var bundle = SignedBundle(t);

        var a = RealFrameCritic.ExploreFromBundle(
            req, t, plan, bundle, "shot_i3", EmbodimentId, ArchetypeKind.Hero, 11, 4, D, E, N);
        var b = RealFrameCritic.ExploreFromBundle(
            req, t, plan, bundle, "shot_i3", EmbodimentId, ArchetypeKind.Hero, 11, 4, D, E, N);

        a.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.BestVariantIndex.Should().Be(b.BestVariantIndex);
    }

    [Fact]
    public void ExploreFromBundle_different_frames_change_bundle_hash()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var bundle1 = SignedBundle(t, seed: 1);
        var bundle2 = SignedBundle(t, seed: 2);

        var a = RealFrameCritic.ExploreFromBundle(
            req, t, plan, bundle1, "shot_i3", EmbodimentId, ArchetypeKind.Hero, 11, 4, D, E, N);
        var b = RealFrameCritic.ExploreFromBundle(
            req, t, plan, bundle2, "shot_i3", EmbodimentId, ArchetypeKind.Hero, 11, 4, D, E, N);

        a.BundleHashBlake2b.Should().NotBe(b.BundleHashBlake2b);
    }

    [Fact]
    public void ExploreFromBundle_throws_when_bundle_unsigned()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var bundle = SignedBundle(t) with { BundleHashBlake2b = "" };

        var act = () => RealFrameCritic.ExploreFromBundle(
            req, t, plan, bundle, "shot_i3", EmbodimentId, ArchetypeKind.Hero, 11, 4, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.rpr.critic|bundle-unsigned");
    }

    [Fact]
    public void ExploreFromBundle_throws_on_beat_mismatch()
    {
        var req = SignedRequest();
        var t = SignedTensor();
        var plan = SignedPlan(t);
        var otherTensor = SignedTensor("beat_other");
        var bundle = SignedBundle(otherTensor);

        var act = () => RealFrameCritic.ExploreFromBundle(
            req, t, plan, bundle, "shot_i3", EmbodimentId, ArchetypeKind.Hero, 11, 4, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.rpr.critic|beat-mismatch*");
    }
}

// Bharat Cinema OS · Tier 5.4 · BRF Phase 28 lock gate.
//
// Env: RUN_BRF_PHASE28_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.BrfPhase28LockGate;

public sealed class BrfPhase28TripleProjectionLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_BRF_PHASE28_LOCK") == "1";

    private static IReadOnlyDictionary<EmotionFieldId, double> Vec(params (EmotionFieldId k, double v)[] kvs)
    {
        var d = new Dictionary<EmotionFieldId, double>();
        foreach (var ef in Enum.GetValues<EmotionFieldId>()) d[ef] = 0.0;
        foreach (var (k, v) in kvs) d[k] = v;
        return d;
    }

    private static BrfState SampleState()
    {
        var anchor = LokaAnchorSigner.Mint(LokaAnchorId.Kurukshetra,
            Vec((EmotionFieldId.Rudra, 0.5), (EmotionFieldId.Vira, 0.5)),
            -0.3, +0.7, "battlefield-plain", LanguageNativityLane.Lane02, D, E, N);
        var snap = new EmotionField(0.1, 0.05, 0.10, 0.35, 0.30, 0.0, 0.05, 0.0, 0.05);
        return BrfStateSigner.Mint(anchor, snap, "scene-evt-batch", 7L, "trace-T", D, E, N);
    }

    private static BrfProjectionMatrix Matrix(BrfProjectionKind kind, string fp)
        => BrfProjectionMatrixSigner.Mint(kind, fp, D, E, N);

    // ---- ungated pins ----

    [Fact] public void Schemas_Pinned()
    {
        BrfProjectionMatrix.SchemaTag.Should().Be("cinema.world.brf.projection.matrix.v1");
        BrfProjection      .SchemaTag.Should().Be("cinema.world.brf.projection.v1");
        BrfProjection      .LayerCount.Should().Be(9);
    }

    [Fact] public void Namespaces_Pinned()
    {
        BrfProjectionMatrixSigner.Ns.Should().Be("cinema.world.brf.projection.matrix");
        BrfProjector             .Ns.Should().Be("cinema.world.brf.projection");
    }

    [Fact] public void ThreeProjectionKinds_Contiguous()
    {
        Enum.GetValues<BrfProjectionKind>().Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3);
    }

    // ---- env-gated ----

    [Fact] public void Matrix_RoundTrip_Per_Kind()
    {
        if (!Active) return;
        foreach (var k in Enum.GetValues<BrfProjectionKind>())
        {
            var m = Matrix(k, $"params-{k}");
            BrfProjectionMatrixSigner.Verify(m, E, N).Should().BeTrue();
            m.Ordinal.Should().Be((int)k);
        }
    }

    [Fact] public void Projection_RoundTrip_Verify()
    {
        if (!Active) return;
        var s = SampleState();
        var m = Matrix(BrfProjectionKind.AudienceBody, "audience-dial=adult|lane=02|lived=cinema");
        var p = BrfProjector.Apply(s, m, D, E, N);
        BrfProjector.Verify(p, E, N).Should().BeTrue();
        p.SourceBrfStateHashBlake2bHex.Should().Be(s.CanonicalHashBlake2bHex);
    }

    [Fact] public void ThreeProjections_Pairwise_Distinct_On_4_Of_9_Layers()
    {
        if (!Active) return;
        var s  = SampleState();
        var p1 = BrfProjector.Apply(s, Matrix(BrfProjectionKind.CharacterMirror,   "soul=krishna"),  D, E, N);
        var p2 = BrfProjector.Apply(s, Matrix(BrfProjectionKind.AntagonistPressure,"soul=duryodhana"),D, E, N);
        var p3 = BrfProjector.Apply(s, Matrix(BrfProjectionKind.AudienceBody,      "dial=adult"),    D, E, N);
        BrfProjector.LayerDiffCount(p1, p2).Should().BeGreaterThanOrEqualTo(4);
        BrfProjector.LayerDiffCount(p1, p3).Should().BeGreaterThanOrEqualTo(4);
        BrfProjector.LayerDiffCount(p2, p3).Should().BeGreaterThanOrEqualTo(4);
    }

    [Fact] public void Mirror_Sets_WideReverence_Reflection_Introspective()
    {
        if (!Active) return;
        var s = SampleState();
        var p = BrfProjector.Apply(s, Matrix(BrfProjectionKind.CharacterMirror, "soul=any"), D, E, N);
        p.CameraGrammar        .Should().Be(CameraGrammar.WideReverence);
        p.NarrativePressure    .Should().Be(NarrativePressure.Reflection);
        p.ConsciousnessBehavior.Should().Be(ConsciousnessBehavior.Introspective);
    }

    [Fact] public void Antagonist_Sets_RapidCut_Conflict_Chaotic()
    {
        if (!Active) return;
        var s = SampleState();
        var p = BrfProjector.Apply(s, Matrix(BrfProjectionKind.AntagonistPressure, "soul=any"), D, E, N);
        p.CameraGrammar        .Should().Be(CameraGrammar.RapidCut);
        p.NarrativePressure    .Should().Be(NarrativePressure.Conflict);
        p.ConsciousnessBehavior.Should().Be(ConsciousnessBehavior.Chaotic);
    }

    [Fact] public void AudienceBody_Couples_Silence_LowFreq_Reverb()
    {
        if (!Active) return;
        var s = SampleState();
        var p = BrfProjector.Apply(s, Matrix(BrfProjectionKind.AudienceBody, "any"), D, E, N);
        p.AcousticPhysics.SilenceDensity.Should().BeGreaterThan(s.AcousticPhysics.SilenceDensity);
        p.AcousticPhysics.LowFreqHz     .Should().BeGreaterThan(s.AcousticPhysics.LowFreqHz);
        p.AcousticPhysics.ReverbMs      .Should().BeGreaterThan(s.AcousticPhysics.ReverbMs);
    }

    [Fact] public void Deterministic_Replay_Identical_Hashes_100_Reruns()
    {
        if (!Active) return;
        var s = SampleState();
        var m = Matrix(BrfProjectionKind.CharacterMirror, "soul=krishna");
        var first = BrfProjector.Apply(s, m, D, E, N);
        for (int i = 0; i < 100; i++)
        {
            var p = BrfProjector.Apply(s, m, D, E, N);
            p.CanonicalHashBlake2bHex.Should().Be(first.CanonicalHashBlake2bHex);
        }
    }

    [Fact] public void Tamper_Projection_BreaksVerify()
    {
        if (!Active) return;
        var s = SampleState();
        var p = BrfProjector.Apply(s, Matrix(BrfProjectionKind.CharacterMirror, "x"), D, E, N);
        var bad = p with { DestinyWeight = (p.DestinyWeight + 0.1) % 1.0 };
        BrfProjector.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Matrix_BlankParam_Refused()
    {
        if (!Active) return;
        Action act = () => BrfProjectionMatrixSigner.Mint(BrfProjectionKind.CharacterMirror, "", D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*param-blank*");
    }

    [Fact] public void EmotionalBias_L1_Preserved_All_Three_Projections()
    {
        if (!Active) return;
        var s = SampleState();
        foreach (var k in Enum.GetValues<BrfProjectionKind>())
        {
            var p = BrfProjector.Apply(s, Matrix(k, $"x-{k}"), D, E, N);
            p.EmotionalBias.AsArray().Sum().Should().BeApproximately(1.0, 1e-6, $"kind={k}");
        }
    }

    [Fact] public void Projection_ReasonTrace_Has_Three_Plus_Entries_All_With_Ns()
    {
        if (!Active) return;
        var s = SampleState();
        foreach (var k in Enum.GetValues<BrfProjectionKind>())
        {
            var p = BrfProjector.Apply(s, Matrix(k, $"x-{k}"), D, E, N);
            p.ReasonTrace.Count.Should().BeGreaterThanOrEqualTo(BrfProjection.MinReasonTraceCount);
            p.ReasonTrace.Should().OnlyContain(r => r.StartsWith("cinema.world.brf.projection/"));
        }
    }

    [Fact] public void AntagonistPressure_Raises_LowFreq_And_Compression()
    {
        if (!Active) return;
        var s = SampleState();
        var p = BrfProjector.Apply(s, Matrix(BrfProjectionKind.AntagonistPressure, "x"), D, E, N);
        p.AcousticPhysics.LowFreqHz       .Should().BeGreaterThan(s.AcousticPhysics.LowFreqHz);
        p.AcousticPhysics.CompressionRatio.Should().BeGreaterThan(s.AcousticPhysics.CompressionRatio);
    }
}

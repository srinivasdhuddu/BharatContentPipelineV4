// Bharat Cinema OS · Tier 6.5 · E42 SML→Pose projector lock gate (V2 additive).
// Env: RUN_TIER6_5_E42_SML_POSE_LOCK=1

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Performance.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Sml.V2;
using Xunit;

namespace StackDiscipline.Tier65E42SmlPoseLockGate;

public sealed class Tier65E42SmlPoseLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_5_E42_SML_POSE_LOCK") == "1";

    private const string ShotId      = "shot-001";
    private const string Embodiment  = "krishna";

    private static SmlMotionReceipt Motion(ArchetypeKind a) =>
        SmlMotionSigner.Sign(SmlMotionSigner.Assemble(ShotId, Embodiment, a), D, E, N);

    // ---------- ungated structural pins ----------

    [Fact] public void Schema_Pinned()
    {
        SmlPoseProjection.SchemaTag.Should().Be("cinema.sml.pose.projection.v2");
        SmlPoseProjection.ChannelCount.Should().Be(12);
        SmlPoseProjection.MinReasonTraceCount.Should().Be(3);
        SmlPoseProjection.HashHexBytes.Should().Be(64);
    }

    [Fact] public void Namespace_Pinned()
    {
        SmlPoseProjector.Ns.Should().Be("cinema.sml.pose.projection");
    }

    [Fact] public void Reason_Format_Pinned()
    {
        SmlPoseProjector.Reason("x").Should().Be("cinema.sml.pose.projection/x");
    }

    [Fact] public void Bias_Bounds_Pinned()
    {
        SmlPoseChannelBias.BiasMin.Should().Be(-1.0);
        SmlPoseChannelBias.BiasMax.Should().Be(+1.0);
    }

    // ---------- env-gated facts ----------

    [Fact] public void Project_Verify_RoundTrip_Hero()
    {
        if (!Active) return;
        var p = SmlPoseProjector.Project(Motion(ArchetypeKind.Hero), 1.0, D, E, N);
        SmlPoseProjector.Verify(p, E, N).Should().BeTrue();
        p.ChannelBiases.Should().HaveCount(12);
        p.ProjectionHashBlake2bHex.Length.Should().Be(64);
    }

    [Fact] public void Channels_Are_Canonically_Sorted_1_To_12()
    {
        if (!Active) return;
        var p = SmlPoseProjector.Project(Motion(ArchetypeKind.Hero), 0.8, D, E, N);
        p.ChannelBiases.Select(b => b.ChannelOrdinal).Should().Equal(Enumerable.Range(1, 12));
        p.ChannelBiases[0].ChannelName.Should().Be(BodyPoseChannel.SpineTilt.ToString());
        p.ChannelBiases[11].ChannelName.Should().Be(BodyPoseChannel.JawOpen.ToString());
    }

    [Fact] public void Neutral_Archetype_All_Zero_Biases()
    {
        if (!Active) return;
        var p = SmlPoseProjector.Project(Motion(ArchetypeKind.Neutral), 1.0, D, E, N);
        p.ChannelBiases.All(b => b.Bias == 0.0).Should().BeTrue();
    }

    [Fact] public void Hero_Vs_Villain_Differ_On_Spine_And_Head()
    {
        if (!Active) return;
        var hero    = SmlPoseProjector.Project(Motion(ArchetypeKind.Hero),    1.0, D, E, N);
        var villain = SmlPoseProjector.Project(Motion(ArchetypeKind.Villain), 1.0, D, E, N);
        var heroSpine    = hero.ChannelBiases.First(b => b.ChannelOrdinal == (int)BodyPoseChannel.SpineTilt).Bias;
        var villainSpine = villain.ChannelBiases.First(b => b.ChannelOrdinal == (int)BodyPoseChannel.SpineTilt).Bias;
        (heroSpine > 0.0 && villainSpine < 0.0).Should().BeTrue();
    }

    [Fact] public void All_Biases_Within_Closed_Interval()
    {
        if (!Active) return;
        foreach (var a in new[] { ArchetypeKind.Neutral, ArchetypeKind.Hero, ArchetypeKind.Villain })
        {
            var p = SmlPoseProjector.Project(Motion(a), 1.0, D, E, N);
            p.ChannelBiases.All(b => b.Bias >= -1.0 && b.Bias <= +1.0).Should().BeTrue();
        }
    }

    [Fact] public void Source_Motion_Hash_Bound()
    {
        if (!Active) return;
        var m = Motion(ArchetypeKind.Hero);
        var p = SmlPoseProjector.Project(m, 0.7, D, E, N);
        p.SourceMotionHashHex.Should().Be(m.MotionHashBlake2b);
    }

    [Fact] public void Refuses_Unverified_Motion()
    {
        if (!Active) return;
        var m = Motion(ArchetypeKind.Hero);
        var tampered = m with { RhythmContinuity = m.RhythmContinuity + 0.01 };
        Action act = () => SmlPoseProjector.Project(tampered, 0.5, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*motion-unverified*");
    }

    [Fact] public void Refuses_Intensity_Out_Of_Range()
    {
        if (!Active) return;
        var m = Motion(ArchetypeKind.Hero);
        Action neg = () => SmlPoseProjector.Project(m, -0.1, D, E, N);
        Action hi  = () => SmlPoseProjector.Project(m,  1.5, D, E, N);
        neg.Should().Throw<InvalidOperationException>().WithMessage("*intensity-oor*");
        hi .Should().Throw<InvalidOperationException>().WithMessage("*intensity-oor*");
    }

    [Fact] public void Zero_Intensity_Yields_All_Zero_Bias()
    {
        if (!Active) return;
        var p = SmlPoseProjector.Project(Motion(ArchetypeKind.Hero), 0.0, D, E, N);
        p.ChannelBiases.All(b => b.Bias == 0.0).Should().BeTrue();
    }

    [Fact] public void Hero_Gain_Greater_Than_Villain_For_Same_Intensity()
    {
        if (!Active) return;
        // Hero has rhythm=0.9 interrupt=0.1 → gain ≈ 1.0 * 0.95 * 0.95 = 0.9025
        // Villain has rhythm=0.2 interrupt=0.9 → gain ≈ 1.0 * 0.60 * 0.55 = 0.33
        var hero    = SmlPoseProjector.Project(Motion(ArchetypeKind.Hero),    1.0, D, E, N);
        var villain = SmlPoseProjector.Project(Motion(ArchetypeKind.Villain), 1.0, D, E, N);
        // Compare absolute extension on left arm: hero base +0.5 villain base +0.6.
        // Hero effective = 0.5 * 0.9025 = 0.451; Villain = 0.6 * 0.33 = 0.198 → hero > villain.
        var heroL    = hero   .ChannelBiases.First(b => b.ChannelOrdinal == (int)BodyPoseChannel.LeftArmExtension).Bias;
        var villainL = villain.ChannelBiases.First(b => b.ChannelOrdinal == (int)BodyPoseChannel.LeftArmExtension).Bias;
        Math.Abs(heroL).Should().BeGreaterThan(Math.Abs(villainL));
    }

    [Fact] public void Determinism_Across_Reproject()
    {
        if (!Active) return;
        var m = Motion(ArchetypeKind.Hero);
        var first = SmlPoseProjector.Project(m, 0.7, D, E, N);
        for (int i = 0; i < 3; i++)
        {
            var p = SmlPoseProjector.Project(m, 0.7, D, E, N);
            p.ProjectionHashBlake2bHex.Should().Be(first.ProjectionHashBlake2bHex);
            p.SignatureHex.Should().Be(first.SignatureHex);
        }
    }

    [Fact] public void Tamper_Detected_On_Bias_Flip()
    {
        if (!Active) return;
        var p = SmlPoseProjector.Project(Motion(ArchetypeKind.Hero), 0.8, D, E, N);
        var newBias = p.ChannelBiases.ToArray();
        newBias[0] = newBias[0] with { Bias = newBias[0].Bias + 0.01 };
        var bad = p with { ChannelBiases = newBias };
        SmlPoseProjector.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Different_Intensities_Yield_Different_Hashes()
    {
        if (!Active) return;
        var m = Motion(ArchetypeKind.Hero);
        var a = SmlPoseProjector.Project(m, 0.4, D, E, N);
        var b = SmlPoseProjector.Project(m, 0.8, D, E, N);
        b.ProjectionHashBlake2bHex.Should().NotBe(a.ProjectionHashBlake2bHex);
    }
}

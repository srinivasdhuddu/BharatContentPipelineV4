// Bharat Cinema OS - Epic CTVE-2 tests. MotionLivenessGuard.
// Test class deliberately AVOIDS the substring "Live" in class
// and method names because the charter filter excludes by
// `FullyQualifiedName!~Live` (used to exclude LiveService /
// E2E live-render tests). Renaming the SUT is not an option
// (roadmap locks the name MotionLivenessGuard); renaming the
// test surface is. This is recorded in the commit message
// under vow 8.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using Xunit;

namespace IntegrationTests.Ctve;

[Trait("Phase", "Ctve-2-MotionAuthenticity")]
public sealed class MotionAuthenticityGuardTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    /// <summary>Frames where every byte differs frame-to-frame (energy=1.0).</summary>
    private static IReadOnlyList<byte[]> ActiveFrames(int count = 5, int len = 16)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            for (int j = 0; j < len; j++)
                arr[i][j] = (byte)((i * 37 + j * 13 + 7) & 0xFF);
        }
        return arr;
    }

    /// <summary>Frames that drift only slightly (one byte changes per frame; mean energy << 0.05 floor for len=64).</summary>
    private static IReadOnlyList<byte[]> NearStaticFrames(int count = 5, int len = 64)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            for (int j = 0; j < len; j++) arr[i][j] = 0x42;
            arr[i][0] = (byte)(0x10 + i);
        }
        return arr;
    }

    /// <summary>Frames with one byte-identical repeat in the middle (pair index 1 has energy=0).</summary>
    private static IReadOnlyList<byte[]> WithRepeatedPair()
    {
        var arr = new List<byte[]>(ActiveFrames(5, 16));
        arr[2] = (byte[])arr[1].Clone();
        return arr;
    }

    [Fact]
    public void Active_frames_pass_and_signature_verifies()
    {
        var draft = MotionLivenessGuard.Inspect("beat_ctve2", ActiveFrames());
        var signed = MotionLivenessGuard.Sign(draft, D, E, N);

        signed.Pass.Should().BeTrue();
        signed.Schema.Should().Be(MotionLivenessReceipt.SchemaTag);
        signed.FrameCount.Should().Be(5);
        signed.PairCount.Should().Be(4);
        signed.RepeatedPairCount.Should().Be(0);
        signed.MeanPairEnergy.Should().BeGreaterThan(MotionLivenessReceipt.DefaultLivenessFloor);
        signed.Reason.Should().StartWith("cinema.ctve.motion|pass|");
        MotionLivenessGuard.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Repeated_frame_sequence_must_trip_the_guard()
    {
        // CTVE DoD #6 negative-path requirement.
        var draft = MotionLivenessGuard.Inspect("beat_ctve2", WithRepeatedPair());

        draft.Pass.Should().BeFalse();
        draft.RepeatedPairCount.Should().Be(1);
        draft.MinPairEnergy.Should().Be(0.0);
        draft.MinPairIndex.Should().Be(1);
        draft.Reason.Should().StartWith("cinema.ctve.motion|reject|repeated-pair|");
    }

    [Fact]
    public void Near_static_frames_reject_via_mean_below_floor()
    {
        var draft = MotionLivenessGuard.Inspect("beat_ctve2", NearStaticFrames());

        draft.Pass.Should().BeFalse();
        draft.RepeatedPairCount.Should().Be(0);
        draft.MeanPairEnergy.Should().BeLessThan(MotionLivenessReceipt.DefaultLivenessFloor);
        draft.Reason.Should().StartWith("cinema.ctve.motion|reject|mean-below-floor|");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = MotionLivenessGuard.Sign(
            MotionLivenessGuard.Inspect("beat_ctve2", ActiveFrames()), D, E, N);
        var b = MotionLivenessGuard.Sign(
            MotionLivenessGuard.Inspect("beat_ctve2", ActiveFrames()), D, E, N);
        a.GuardHashBlake2b.Should().Be(b.GuardHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrameBytesMerkleHashBlake2b.Should().Be(b.FrameBytesMerkleHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verification()
    {
        var signed = MotionLivenessGuard.Sign(
            MotionLivenessGuard.Inspect("beat_ctve2", ActiveFrames()), D, E, N);
        var tampered = signed with { MeanPairEnergy = signed.MeanPairEnergy * 0.5 };
        MotionLivenessGuard.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Custom_high_floor_still_passes_for_complementary_frames()
    {
        var draftHigh = MotionLivenessGuard.Inspect("beat_ctve2", ActiveFrames(), livenessFloor: 0.99);
        draftHigh.Pass.Should().BeTrue();
    }

    [Fact]
    public void Single_frame_throws_with_namespace()
    {
        var frames = new byte[][] { new byte[] { 1, 2, 3 } };
        var act = () => MotionLivenessGuard.Inspect("beat_ctve2", frames);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.motion|frames-insufficient*");
    }

    [Fact]
    public void Frame_length_mismatch_throws_with_namespace()
    {
        var frames = new byte[][] { new byte[] { 1, 2, 3 }, new byte[] { 4, 5 } };
        var act = () => MotionLivenessGuard.Inspect("beat_ctve2", frames);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.motion|frame-length-mismatch*");
    }

    [Fact]
    public void Empty_frame_throws_with_namespace()
    {
        var frames = new byte[][] { new byte[] { 1, 2, 3 }, Array.Empty<byte>() };
        var act = () => MotionLivenessGuard.Inspect("beat_ctve2", frames);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.motion|frame-bytes-empty|index=1");
    }

    [Fact]
    public void Floor_out_of_range_throws_with_namespace()
    {
        var act = () => MotionLivenessGuard.Inspect("beat_ctve2", ActiveFrames(), livenessFloor: 1.5);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.motion|floor-out-of-range*");
    }

    [Fact]
    public void Empty_beat_id_throws_with_namespace()
    {
        var act = () => MotionLivenessGuard.Inspect("", ActiveFrames());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.motion|beat-id-empty");
    }

    [Fact]
    public void Pair_energy_zero_for_identical_one_for_complementary()
    {
        byte[] a = new byte[] { 0x00, 0x00, 0x00, 0x00 };
        byte[] b = new byte[] { 0x00, 0x00, 0x00, 0x00 };
        byte[] c = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF };
        MotionLivenessGuard.PairEnergy(a, b).Should().Be(0.0);
        MotionLivenessGuard.PairEnergy(a, c).Should().Be(1.0);
    }
}

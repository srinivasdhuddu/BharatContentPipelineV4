// Bharat Cinema OS - Epic CTVE-1 tests. PlaceholderPHashGuard.
// Negative-path test mandatory per CTVE DoD #6: the Phase F
// placeholder bytes MUST trip the guard.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using Xunit;

namespace IntegrationTests.Ctve;

[Trait("Phase", "Ctve-1-PHash")]
public sealed class PlaceholderPHashGuardTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static IReadOnlyList<byte[]> RealLookingFrames(int count = 4, byte seed = 1)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
            arr[i] = new byte[] { seed, (byte)i, 0x42, 0x99, 0xAB, 0xCD, 0xEF, 0x10, 0x55, 0xAA };
        return arr;
    }

    [Fact]
    public void Real_looking_frames_pass_and_signature_verifies()
    {
        var draft = PlaceholderPHashGuard.Inspect("beat_ctve1", RealLookingFrames());
        var signed = PlaceholderPHashGuard.Sign(draft, D, E, N);

        signed.Pass.Should().BeTrue();
        signed.MinObservedDistance.Should().BeGreaterThan(PHashGuardReceipt.DefaultRejectionThreshold);
        signed.Schema.Should().Be(PHashGuardReceipt.SchemaTag);
        signed.BeatId.Should().Be("beat_ctve1");
        signed.FrameCount.Should().Be(4);
        signed.Reason.Should().StartWith("cinema.ctve.phash|pass|");
        PlaceholderPHashGuard.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Phase_F_placeholder_bytes_must_trip_the_guard()
    {
        // CTVE DoD negative-path requirement.
        var fake = Encoding.UTF8.GetBytes("phase-f-frame-fixture-bytes-2026-05-04");
        var frames = new byte[][] { RealLookingFrames()[0], fake, RealLookingFrames()[1] };

        var draft = PlaceholderPHashGuard.Inspect("beat_ctve1", frames);

        draft.Pass.Should().BeFalse();
        draft.MinObservedDistance.Should().Be(0);
        draft.MinObservedFrameIndex.Should().Be(1);
        draft.MinObservedRegistryLabel.Should().Be("phase-f-frame-fixture");
        draft.Reason.Should().StartWith("cinema.ctve.phash|reject|frame=1|match=phase-f-frame-fixture|");
    }

    [Fact]
    public void Solid_black_frame_trips_the_guard()
    {
        var frames = new byte[][] { RealLookingFrames()[0], new byte[1024], RealLookingFrames()[1] };

        var draft = PlaceholderPHashGuard.Inspect("beat_ctve1", frames);

        draft.Pass.Should().BeFalse();
        draft.MinObservedRegistryLabel.Should().Be("solid-black-1024");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = PlaceholderPHashGuard.Sign(
            PlaceholderPHashGuard.Inspect("beat_ctve1", RealLookingFrames()), D, E, N);
        var b = PlaceholderPHashGuard.Sign(
            PlaceholderPHashGuard.Inspect("beat_ctve1", RealLookingFrames()), D, E, N);
        a.GuardHashBlake2b.Should().Be(b.GuardHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrameBytesMerkleHashBlake2b.Should().Be(b.FrameBytesMerkleHashBlake2b);
        a.RegistryHashBlake2b.Should().Be(b.RegistryHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verification()
    {
        var signed = PlaceholderPHashGuard.Sign(
            PlaceholderPHashGuard.Inspect("beat_ctve1", RealLookingFrames()), D, E, N);
        var tampered = signed with { MinObservedDistance = signed.MinObservedDistance - 1 };
        PlaceholderPHashGuard.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Custom_registry_is_honoured_and_changes_registry_hash()
    {
        var custom = new List<PlaceholderFixture>
        {
            new("only-the-fake", Encoding.UTF8.GetBytes("custom-fake-payload-xyz")),
        };
        // Without phase-f in registry, the phase-f placeholder
        // fingerprint won't match anything close, so frames pass.
        var fake = Encoding.UTF8.GetBytes("phase-f-frame-fixture-bytes-2026-05-04");
        var frames = new byte[][] { fake };

        var draftDefault = PlaceholderPHashGuard.Inspect("beat_ctve1", frames);
        var draftCustom = PlaceholderPHashGuard.Inspect("beat_ctve1", frames, custom);

        draftDefault.Pass.Should().BeFalse();
        draftCustom.Pass.Should().BeTrue();
        draftDefault.RegistryHashBlake2b.Should().NotBe(draftCustom.RegistryHashBlake2b);
    }

    [Fact]
    public void Empty_frame_list_throws_with_namespace()
    {
        var act = () => PlaceholderPHashGuard.Inspect("beat_ctve1", Array.Empty<byte[]>());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.phash|frames-empty");
    }

    [Fact]
    public void Empty_frame_at_index_throws_with_namespace()
    {
        var frames = new byte[][]
        {
            RealLookingFrames()[0], RealLookingFrames()[1], Array.Empty<byte>(),
        };
        var act = () => PlaceholderPHashGuard.Inspect("beat_ctve1", frames);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.phash|frame-bytes-empty|index=2");
    }

    [Fact]
    public void Threshold_out_of_range_throws_with_namespace()
    {
        var act = () => PlaceholderPHashGuard.Inspect("beat_ctve1", RealLookingFrames(), rejectionThreshold: 99);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.phash|threshold-out-of-range*");
    }

    [Fact]
    public void Empty_beat_id_throws_with_namespace()
    {
        var act = () => PlaceholderPHashGuard.Inspect("", RealLookingFrames());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.phash|beat-id-empty");
    }

    [Fact]
    public void Hamming_zero_for_identical_fingerprints()
    {
        var bytes = Encoding.UTF8.GetBytes("hello world");
        var fp = PlaceholderPHashGuard.Fingerprint(bytes);
        PlaceholderPHashGuard.Hamming64(fp, fp).Should().Be(0);
        PlaceholderPHashGuard.Hamming64(fp, ~fp).Should().Be(64);
    }
}

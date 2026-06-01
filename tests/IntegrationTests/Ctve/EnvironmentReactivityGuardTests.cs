// Bharat Cinema OS - Epic CTVE-4 tests. EnvironmentReactivityGuard.
//
// Test class name `EnvironmentReactivityGuardTests` deliberately
// avoids the charter-filter substrings `Live`, `E2E`,
// `LiveService` (see CTVE-2 charter-filter naming hazard).

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using Xunit;

namespace IntegrationTests.Ctve;

[Trait("Phase", "Ctve-4-EnvironmentReactivity")]
public sealed class EnvironmentReactivityGuardTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_ctve4";

    private static EnsEmotionalTensor HighLightTensor() =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(Beat, tension: 0.0, divinity: 1.0, grief: 0.0,
                intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 1.0, warPressure: 0.0),
            D, E, N);

    private static EnsEmotionalTensor StaticEnvTensor() =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(Beat, tension: 0.0, divinity: 0.0, grief: 0.0,
                intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 0.0, warPressure: 0.0),
            D, E, N);

    private static MeiEnvironmentReceipt SignedMei(EnsEmotionalTensor t) =>
        MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(t, "founders-arc", "bharat-classical"),
            D, E, N);

    /// <summary>Frames whose mean luminance walks 20,60,100,140,180 / 255 - range ~0.627.</summary>
    private static IReadOnlyList<byte[]> ReactiveFrames(int count = 5, int len = 64)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            byte v = (byte)(20 + i * 40);
            for (int j = 0; j < len; j++) arr[i][j] = v;
        }
        return arr;
    }

    /// <summary>Frames all 0x80, mean luminance identical every frame - range 0.</summary>
    private static IReadOnlyList<byte[]> FlatFrames(int count = 5, int len = 64)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            for (int j = 0; j < len; j++) arr[i][j] = 0x80;
        }
        return arr;
    }

    [Fact]
    public void Reactive_frames_under_declared_shift_pass_and_signature_verifies()
    {
        var mei = SignedMei(HighLightTensor());
        mei.LightDensity.Should().BeGreaterThan(EnvironmentReactivityReceipt.DefaultDeclarationFloor);

        var draft = EnvironmentReactivityGuard.Inspect(Beat, mei, ReactiveFrames());
        var signed = EnvironmentReactivityGuard.Sign(draft, D, E, N);

        signed.Pass.Should().BeTrue();
        signed.Schema.Should().Be(EnvironmentReactivityReceipt.SchemaTag);
        signed.FrameCount.Should().Be(5);
        signed.DeclaredLightDensity.Should().Be(mei.LightDensity);
        signed.MeiEnvironmentHashBlake2b.Should().Be(mei.EnvironmentHashBlake2b);
        signed.LuminanceRange.Should().BeGreaterThan(signed.RequiredLuminanceRange);
        signed.Reason.Should().StartWith("cinema.ctve.env|pass|");
        EnvironmentReactivityGuard.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Flat_frames_under_declared_shift_must_trip_the_guard()
    {
        // CTVE DoD #6 negative-path requirement.
        var mei = SignedMei(HighLightTensor());
        var draft = EnvironmentReactivityGuard.Inspect(Beat, mei, FlatFrames());

        draft.Pass.Should().BeFalse();
        draft.LuminanceRange.Should().Be(0.0);
        draft.RequiredLuminanceRange.Should().BeGreaterThan(0.0);
        draft.Reason.Should().StartWith("cinema.ctve.env|reject|flat-under-declared-shift|");
    }

    [Fact]
    public void Flat_frames_under_static_declaration_pass_trivially()
    {
        // Below-floor declared shift: nothing to enforce.
        var mei = SignedMei(StaticEnvTensor());
        mei.LightDensity.Should().BeLessThan(EnvironmentReactivityReceipt.DefaultDeclarationFloor);

        var draft = EnvironmentReactivityGuard.Inspect(Beat, mei, FlatFrames());
        draft.Pass.Should().BeTrue();
        draft.Reason.Should().StartWith("cinema.ctve.env|pass|declared-below-floor|");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var mei = SignedMei(HighLightTensor());
        var a = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(Beat, mei, ReactiveFrames()), D, E, N);
        var b = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(Beat, mei, ReactiveFrames()), D, E, N);
        a.GuardHashBlake2b.Should().Be(b.GuardHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrameBytesMerkleHashBlake2b.Should().Be(b.FrameBytesMerkleHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verification()
    {
        var mei = SignedMei(HighLightTensor());
        var signed = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(Beat, mei, ReactiveFrames()), D, E, N);
        var tampered = signed with { LuminanceRange = signed.LuminanceRange * 0.5 };
        EnvironmentReactivityGuard.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_mei_throws_with_namespace()
    {
        var draftMei = MeiEnvironmentSigner.Assemble(HighLightTensor(), "s", "n");
        var act = () => EnvironmentReactivityGuard.Inspect(Beat, draftMei, ReactiveFrames());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.env|mei-unsigned");
    }

    [Fact]
    public void Beat_mismatch_throws_with_namespace()
    {
        var otherTensor = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("beat_other", tension: 0.0, divinity: 1.0,
                grief: 0.0, intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 1.0, warPressure: 0.0),
            D, E, N);
        var mei = SignedMei(otherTensor);
        var act = () => EnvironmentReactivityGuard.Inspect(Beat, mei, ReactiveFrames());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.env|beat-mismatch*");
    }

    [Fact]
    public void Single_frame_throws_with_namespace()
    {
        var mei = SignedMei(HighLightTensor());
        var frames = new byte[][] { new byte[] { 1, 2, 3 } };
        var act = () => EnvironmentReactivityGuard.Inspect(Beat, mei, frames);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.env|frames-insufficient*");
    }

    [Fact]
    public void Frame_length_mismatch_throws_with_namespace()
    {
        var mei = SignedMei(HighLightTensor());
        var frames = new byte[][] { new byte[] { 1, 2, 3 }, new byte[] { 4, 5 } };
        var act = () => EnvironmentReactivityGuard.Inspect(Beat, mei, frames);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.env|frame-length-mismatch*");
    }

    [Fact]
    public void Empty_frame_throws_with_namespace()
    {
        var mei = SignedMei(HighLightTensor());
        var frames = new byte[][] { new byte[] { 1, 2, 3 }, Array.Empty<byte>() };
        var act = () => EnvironmentReactivityGuard.Inspect(Beat, mei, frames);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.env|frame-bytes-empty|index=1");
    }

    [Fact]
    public void Empty_beat_id_throws_with_namespace()
    {
        var mei = SignedMei(HighLightTensor());
        var act = () => EnvironmentReactivityGuard.Inspect("", mei, ReactiveFrames());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.env|beat-id-empty");
    }

    [Fact]
    public void Declaration_floor_or_sensitivity_out_of_range_throws_with_namespace()
    {
        var mei = SignedMei(HighLightTensor());
        var actFloor = () => EnvironmentReactivityGuard.Inspect(Beat, mei, ReactiveFrames(), declarationFloor: -0.1);
        actFloor.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.env|declaration-floor-out-of-range*");

        var actSens = () => EnvironmentReactivityGuard.Inspect(Beat, mei, ReactiveFrames(), sensitivity: 0.0);
        actSens.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.env|sensitivity-out-of-range*");
    }
}

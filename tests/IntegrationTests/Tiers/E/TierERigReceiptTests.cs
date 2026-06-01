// E5.H4 — Tier-E lighting + HDRI rig receipt (KAN).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.E.V1.Rig;
using SharedLibrary.Intelligence.Tiers.E.V1.Scene;
using Xunit;

namespace IntegrationTests.Tiers.E;

[Trait("Phase", "Real-H4")]
public sealed class TierERigReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierESceneRequest SignedScene() => TierESceneRequestSigner.Sign(new TierESceneRequest(
        TierESceneRequest.SchemaTag, "e13_s01", "scene-cycles-1", 73L,
        "blender-cycles-4.x", 64, 64, 4, 24, 64, 8, "", ""), D, E, N);

    private static ImmutableArray<TierELight> TwoLights() => ImmutableArray.Create(
        new TierELight(0, "key", 1, 2, 3, 32000, 32000, 32000, 1_000_000L),
        new TierELight(1, "fill", -1, 0, 2, 16000, 16000, 24000, 500_000L));

    private static TierECameraRig Cam() => new(0, 0, 5, 0, 0, 0, 50_000_000L);

    private static TierEHdriEnv Hdri() => new("studio_2k", 0, 0);

    private static TierERigReceipt SignedRig() => TierERigReceiptSigner.Sign(
        TierERigReceiptSigner.Assemble(SignedScene(), "e13_s01", TwoLights(), Cam(), Hdri(), E, N), D, E, N);

    [Fact]
    public void Signed_Rig_Verifies()
    {
        TierERigReceiptSigner.Verify(SignedRig(), E, N).Should().BeTrue();
    }

    [Fact]
    public void Refuses_Scene_Request_Unsigned()
    {
        var scene = SignedScene() with { Seed = 999L };
        Action act = () => TierERigReceiptSigner.Assemble(scene, "x", TwoLights(), Cam(), Hdri(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.rig|scene-request-unsigned");
    }

    [Fact]
    public void Refuses_Lights_Default()
    {
        Action act = () => TierERigReceiptSigner.Assemble(SignedScene(), "x", default, Cam(), Hdri(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.rig|lights-default");
    }

    [Fact]
    public void Refuses_Lights_Empty()
    {
        Action act = () => TierERigReceiptSigner.Assemble(SignedScene(), "x", ImmutableArray<TierELight>.Empty, Cam(), Hdri(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.rig|lights-empty");
    }

    [Fact]
    public void Refuses_Light_Index_Non_Sequential()
    {
        var bad = ImmutableArray.Create(
            new TierELight(0, "key", 0, 0, 0, 1000, 1000, 1000, 100),
            new TierELight(7, "fill", 0, 0, 0, 1000, 1000, 1000, 100));
        Action act = () => TierERigReceiptSigner.Assemble(SignedScene(), "x", bad, Cam(), Hdri(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.rig|light-index-non-sequential");
    }

    [Fact]
    public void Refuses_Light_Color_Out_Of_Range()
    {
        var bad = ImmutableArray.Create(new TierELight(0, "key", 0, 0, 0, 99999, 0, 0, 100));
        Action act = () => TierERigReceiptSigner.Assemble(SignedScene(), "x", bad, Cam(), Hdri(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.rig|light-color-out-of-range");
    }

    [Fact]
    public void Refuses_Light_Intensity_Negative()
    {
        var bad = ImmutableArray.Create(new TierELight(0, "key", 0, 0, 0, 1000, 1000, 1000, -1));
        Action act = () => TierERigReceiptSigner.Assemble(SignedScene(), "x", bad, Cam(), Hdri(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.rig|light-intensity-negative");
    }

    [Fact]
    public void Refuses_Camera_Fov_Non_Positive()
    {
        var badCam = Cam() with { FovDegMicro = 0 };
        Action act = () => TierERigReceiptSigner.Assemble(SignedScene(), "x", TwoLights(), badCam, Hdri(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.rig|camera-fov-non-positive");
    }

    [Fact]
    public void Refuses_Hdri_Tag_Empty()
    {
        var badHdri = Hdri() with { HdriTag = "" };
        Action act = () => TierERigReceiptSigner.Assemble(SignedScene(), "x", TwoLights(), Cam(), badHdri, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.rig|hdri-tag-empty");
    }

    [Fact]
    public void Tamper_Hdri_Breaks_Verify()
    {
        var signed = SignedRig();
        var tampered = signed with { Hdri = signed.Hdri with { HdriTag = "different" } };
        TierERigReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Rejects_Default_Lights_In_Receipt()
    {
        var signed = SignedRig();
        var tampered = signed with { Lights = default };
        TierERigReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}

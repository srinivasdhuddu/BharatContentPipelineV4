// E3.C4 — Tier-C lighting + camera rig receipt (KAN-241).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.C.V1.Rig;
using SharedLibrary.Intelligence.Tiers.C.V1.Scene;
using Xunit;

namespace IntegrationTests.Tiers.C;

[Trait("Phase", "Real-C4")]
public sealed class TierCRigReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierCSceneRequest Signed(long seed = 73L) => TierCSceneRequestSigner.Sign(new TierCSceneRequest(
        Schema: TierCSceneRequest.SchemaTag,
        ShotId: "t07_s01", SceneId: $"scene-{seed}", Seed: seed,
        RendererTag: "blender-eevee-4.x",
        WidthPx: 64, HeightPx: 64, FrameCount: 24, FrameRate: 24,
        RequestHashBlake2b: "", SignatureHex: ""), D, E, N);

    private static ImmutableArray<TierCLight> ThreeLights() => ImmutableArray.Create(
        new TierCLight(0, "key",   1_000_000L, 1_500_000L,  500_000L, 65535, 60000, 50000, 1_000_000L),
        new TierCLight(1, "fill", -1_000_000L,   500_000L,  500_000L, 50000, 50000, 50000,   500_000L),
        new TierCLight(2, "rim",          0L,   500_000L, -1_000_000L, 20000, 30000, 65535,   250_000L));

    private static TierCCameraRig Camera() =>
        new(0L, 1_000_000L, 5_000_000L, 0L, 0L, 0L, 35_000_000L);

    [Fact]
    public void Assemble_Sign_Verify_RoundTrip()
    {
        var scene = Signed();
        var asm = TierCRigReceiptSigner.Assemble(scene, "t07_s01", ThreeLights(), Camera(), E, N);
        var signed = TierCRigReceiptSigner.Sign(asm, D, E, N);
        TierCRigReceiptSigner.Verify(signed, E, N).Should().BeTrue();
        signed.SceneRequestHashBlake2b.Should().Be(scene.RequestHashBlake2b);
        signed.Schema.Should().Be(TierCRigReceipt.SchemaTag);
    }

    [Fact]
    public void Refuses_Unsigned_Scene_Request()
    {
        var scene = Signed() with { SceneId = "tampered" };
        Action act = () => TierCRigReceiptSigner.Assemble(scene, "t07_s01", ThreeLights(), Camera(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.rig|scene-request-unsigned");
    }

    [Fact]
    public void Refuses_Default_Or_Empty_Lights()
    {
        var scene = Signed();
        Action defAct = () => TierCRigReceiptSigner.Assemble(scene, "x", default, Camera(), E, N);
        defAct.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.rig|lights-default");
        Action emptyAct = () => TierCRigReceiptSigner.Assemble(scene, "x", ImmutableArray<TierCLight>.Empty, Camera(), E, N);
        emptyAct.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.rig|lights-empty");
    }

    [Fact]
    public void Refuses_Non_Sequential_Light_Index()
    {
        var scene = Signed();
        var lights = ImmutableArray.Create(
            new TierCLight(0, "key",  0L, 0L, 0L, 0, 0, 0, 0L),
            new TierCLight(2, "fill", 0L, 0L, 0L, 0, 0, 0, 0L));
        Action act = () => TierCRigReceiptSigner.Assemble(scene, "x", lights, Camera(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.rig|light-index-non-sequential");
    }

    [Fact]
    public void Refuses_Light_Color_Out_Of_Range()
    {
        var scene = Signed();
        var lightsHigh = ImmutableArray.Create(new TierCLight(0, "k", 0L, 0L, 0L, 70000, 0, 0, 0L));
        Action high = () => TierCRigReceiptSigner.Assemble(scene, "x", lightsHigh, Camera(), E, N);
        high.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.rig|light-color-out-of-range");

        var lightsLow = ImmutableArray.Create(new TierCLight(0, "k", 0L, 0L, 0L, 0, -1, 0, 0L));
        Action low = () => TierCRigReceiptSigner.Assemble(scene, "x", lightsLow, Camera(), E, N);
        low.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.rig|light-color-out-of-range");
    }

    [Fact]
    public void Refuses_Light_Intensity_Negative()
    {
        var scene = Signed();
        var lights = ImmutableArray.Create(new TierCLight(0, "k", 0L, 0L, 0L, 0, 0, 0, -1L));
        Action act = () => TierCRigReceiptSigner.Assemble(scene, "x", lights, Camera(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.rig|light-intensity-negative");
    }

    [Fact]
    public void Refuses_Camera_Fov_Non_Positive()
    {
        var scene = Signed();
        var cam0 = Camera() with { FovDegMicro = 0L };
        Action act0 = () => TierCRigReceiptSigner.Assemble(scene, "x", ThreeLights(), cam0, E, N);
        act0.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.rig|camera-fov-non-positive");

        var camNeg = Camera() with { FovDegMicro = -1L };
        Action actNeg = () => TierCRigReceiptSigner.Assemble(scene, "x", ThreeLights(), camNeg, E, N);
        actNeg.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.c.real.rig|camera-fov-non-positive");
    }

    [Fact]
    public void Different_Lights_Yield_Different_Receipt_Hash()
    {
        var scene = Signed();
        var a = TierCRigReceiptSigner.Sign(
            TierCRigReceiptSigner.Assemble(scene, "x", ThreeLights(), Camera(), E, N), D, E, N);
        var altLights = ImmutableArray.Create(
            new TierCLight(0, "key",   1_000_000L, 1_500_000L,  500_000L, 65535, 60000, 50000, 2_000_000L), // intensity differs
            new TierCLight(1, "fill", -1_000_000L,   500_000L,  500_000L, 50000, 50000, 50000,   500_000L),
            new TierCLight(2, "rim",          0L,   500_000L, -1_000_000L, 20000, 30000, 65535,   250_000L));
        var b = TierCRigReceiptSigner.Sign(
            TierCRigReceiptSigner.Assemble(scene, "x", altLights, Camera(), E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Different_Camera_Yields_Different_Receipt_Hash()
    {
        var scene = Signed();
        var a = TierCRigReceiptSigner.Sign(
            TierCRigReceiptSigner.Assemble(scene, "x", ThreeLights(), Camera(), E, N), D, E, N);
        var altCam = Camera() with { YawMicro = 1_000_000L };
        var b = TierCRigReceiptSigner.Sign(
            TierCRigReceiptSigner.Assemble(scene, "x", ThreeLights(), altCam, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tampering_Lights_After_Sign_Breaks_Verify()
    {
        var scene = Signed();
        var signed = TierCRigReceiptSigner.Sign(
            TierCRigReceiptSigner.Assemble(scene, "x", ThreeLights(), Camera(), E, N), D, E, N);
        var tampered = signed with { Lights = ImmutableArray.Create(new TierCLight(0, "k", 0L, 0L, 0L, 0, 0, 0, 0L)) };
        TierCRigReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampering_Camera_After_Sign_Breaks_Verify()
    {
        var scene = Signed();
        var signed = TierCRigReceiptSigner.Sign(
            TierCRigReceiptSigner.Assemble(scene, "x", ThreeLights(), Camera(), E, N), D, E, N);
        var tampered = signed with { Camera = Camera() with { FovDegMicro = 50_000_000L } };
        TierCRigReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}

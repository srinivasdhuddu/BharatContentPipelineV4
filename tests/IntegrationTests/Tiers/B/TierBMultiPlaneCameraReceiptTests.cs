// E2.B4 — Tier-B multi-plane camera receipt (KAN-235).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.B.V1.Camera;
using SharedLibrary.Intelligence.Tiers.B.V1.Depth;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.B;

[Trait("Phase", "Real-B4")]
public sealed class TierBMultiPlaneCameraReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierBDepthReceipt SignedDepth(long seed = 41L)
    {
        var req = TierBDepthRequestSigner.Sign(new TierBDepthRequest(
            TierBDepthRequest.SchemaTag, "t04_s01",
            Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes($"src:{seed}"), 32).Digest),
            "midas-v3.1-small", 32, 32, seed, "", ""), D, E, N);
        var bytes = new byte[32 * 32 * 2];
        return TierBDepthReceiptSigner.Sign(
            TierBDepthReceiptSigner.Assemble(req, bytes, E, N), D, E, N);
    }

    private static ImmutableArray<TierBPlane> ThreePlanes() => ImmutableArray.Create(
        new TierBPlane(0, 0, 21000, -800_000L),
        new TierBPlane(1, 21001, 43000, 0L),
        new TierBPlane(2, 43001, 65535, 800_000L));

    private static ImmutableArray<TierBCameraKeyframe> ThreeKeyframes() => ImmutableArray.Create(
        new TierBCameraKeyframe(0,     0L,       0L, 0L, 0L, 0L, 0L),
        new TierBCameraKeyframe(500,   50_000L,  0L, 0L, 5_000L, 0L, 0L),
        new TierBCameraKeyframe(1000,  100_000L, 0L, 0L, 10_000L, 0L, 0L));

    [Fact]
    public void Assemble_Sign_Verify_RoundTrip()
    {
        var depth = SignedDepth();
        var asm = TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "t04_s01", ThreePlanes(), ThreeKeyframes(), E, N);
        var signed = TierBMultiPlaneCameraReceiptSigner.Sign(asm, D, E, N);
        TierBMultiPlaneCameraReceiptSigner.Verify(signed, E, N).Should().BeTrue();
        signed.DepthReceiptHashBlake2b.Should().Be(depth.ReceiptHashBlake2b);
        signed.Schema.Should().Be(TierBMultiPlaneCameraReceipt.SchemaTag);
    }

    [Fact]
    public void Refuses_Unsigned_Depth_Receipt()
    {
        var depth = SignedDepth() with { ModelTag = "tampered" };
        Action act = () => TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "t04_s01", ThreePlanes(), ThreeKeyframes(), E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.camera|depth-receipt-unsigned");
    }

    [Fact]
    public void Refuses_Default_Or_Empty_Planes()
    {
        var depth = SignedDepth();
        Action defAct = () => TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", default, ThreeKeyframes(), E, N);
        defAct.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.b.real.camera|planes-default");
        Action emptyAct = () => TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", ImmutableArray<TierBPlane>.Empty, ThreeKeyframes(), E, N);
        emptyAct.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.b.real.camera|planes-empty");
    }

    [Fact]
    public void Refuses_Non_Sequential_Plane_Index()
    {
        var depth = SignedDepth();
        var planes = ImmutableArray.Create(
            new TierBPlane(0, 0, 30000, 0L),
            new TierBPlane(2, 30001, 65535, 0L));
        Action act = () => TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", planes, ThreeKeyframes(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.b.real.camera|plane-index-non-sequential");
    }

    [Fact]
    public void Refuses_Invalid_Plane_Depth_Range()
    {
        var depth = SignedDepth();
        var planes = ImmutableArray.Create(new TierBPlane(0, 1000, 999, 0L));
        Action act = () => TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", planes, ThreeKeyframes(), E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.b.real.camera|plane-depth-range-invalid");
    }

    [Fact]
    public void Refuses_Default_Or_Empty_Keyframes()
    {
        var depth = SignedDepth();
        Action defAct = () => TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", ThreePlanes(), default, E, N);
        defAct.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.b.real.camera|keyframes-default");
        Action emptyAct = () => TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", ThreePlanes(), ImmutableArray<TierBCameraKeyframe>.Empty, E, N);
        emptyAct.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.b.real.camera|keyframes-empty");
    }

    [Fact]
    public void Refuses_Non_Monotonic_Keyframe_Times()
    {
        var depth = SignedDepth();
        var kfs = ImmutableArray.Create(
            new TierBCameraKeyframe(0, 0, 0, 0, 0, 0, 0),
            new TierBCameraKeyframe(0, 0, 0, 0, 0, 0, 0));
        Action act = () => TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", ThreePlanes(), kfs, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.b.real.camera|keyframe-time-non-monotonic");
    }

    [Fact]
    public void Different_Keyframes_Yield_Different_Receipt_Hash()
    {
        var depth = SignedDepth();
        var a = TierBMultiPlaneCameraReceiptSigner.Sign(
            TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", ThreePlanes(), ThreeKeyframes(), E, N), D, E, N);
        var altKfs = ImmutableArray.Create(
            new TierBCameraKeyframe(0,     0L,       0L, 0L, 0L, 0L, 0L),
            new TierBCameraKeyframe(500,   60_000L,  0L, 0L, 5_000L, 0L, 0L), // X differs
            new TierBCameraKeyframe(1000,  100_000L, 0L, 0L, 10_000L, 0L, 0L));
        var b = TierBMultiPlaneCameraReceiptSigner.Sign(
            TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", ThreePlanes(), altKfs, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Tampering_Planes_After_Sign_Breaks_Verify()
    {
        var depth = SignedDepth();
        var signed = TierBMultiPlaneCameraReceiptSigner.Sign(
            TierBMultiPlaneCameraReceiptSigner.Assemble(depth, "x", ThreePlanes(), ThreeKeyframes(), E, N), D, E, N);
        var tampered = signed with { Planes = ImmutableArray.Create(new TierBPlane(0, 0, 65535, 999_999L)) };
        TierBMultiPlaneCameraReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}

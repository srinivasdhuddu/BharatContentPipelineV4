// E3.C1 — Tier-C scene request + frame receipt (KAN-238).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.C.V1.Scene;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.C;

[Trait("Phase", "Real-C1")]
public sealed class TierCSceneRequestFrameReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierCSceneRequest Unsigned() => new(
        Schema: TierCSceneRequest.SchemaTag,
        ShotId: "t07_s01",
        SceneId: "scene-cinematic-v1",
        Seed: 73L,
        RendererTag: "blender-eevee-4.x",
        WidthPx: 1920,
        HeightPx: 1080,
        FrameCount: 24,
        FrameRate: 24,
        RequestHashBlake2b: "",
        SignatureHex: "");

    private static byte[] FixtureFrameBytes(string requestHashHex, int frameIndex)
    {
        // Honest fixture: not a real EEVEE render — Blake2b-derived pattern.
        var block = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"fixture-tier-c-frame:{requestHashHex}:{frameIndex}"), 32).Digest;
        return block;
    }

    [Fact]
    public void Request_Sign_Verify_True()
    {
        var signed = TierCSceneRequestSigner.Sign(Unsigned(), D, E, N);
        TierCSceneRequestSigner.Verify(signed, E, N).Should().BeTrue();
        signed.RequestHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Tamper_Each_Request_Field_Breaks_Verify()
    {
        var signed = TierCSceneRequestSigner.Sign(Unsigned(), D, E, N);
        TierCSceneRequestSigner.Verify(signed with { ShotId = "t99_s99" }, E, N).Should().BeFalse();
        TierCSceneRequestSigner.Verify(signed with { SceneId = "tampered" }, E, N).Should().BeFalse();
        TierCSceneRequestSigner.Verify(signed with { Seed = 999L }, E, N).Should().BeFalse();
        TierCSceneRequestSigner.Verify(signed with { RendererTag = "tampered" }, E, N).Should().BeFalse();
        TierCSceneRequestSigner.Verify(signed with { WidthPx = 7 }, E, N).Should().BeFalse();
        TierCSceneRequestSigner.Verify(signed with { HeightPx = 7 }, E, N).Should().BeFalse();
        TierCSceneRequestSigner.Verify(signed with { FrameCount = 7 }, E, N).Should().BeFalse();
        TierCSceneRequestSigner.Verify(signed with { FrameRate = 7 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_Assemble_Refuses_Unsigned_Request()
    {
        var unsigned = Unsigned();
        Action act = () => TierCFrameReceiptSigner.Assemble(unsigned, 0, new byte[8], E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.receipt.sign|request-unsigned");
    }

    [Fact]
    public void Receipt_Assemble_Refuses_Frame_Index_Out_Of_Range()
    {
        var signedReq = TierCSceneRequestSigner.Sign(Unsigned(), D, E, N);
        Action below = () => TierCFrameReceiptSigner.Assemble(signedReq, -1, new byte[8], E, N);
        below.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.receipt.sign|frame-index-out-of-range");
        Action above = () => TierCFrameReceiptSigner.Assemble(signedReq, 24, new byte[8], E, N);
        above.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.receipt.sign|frame-index-out-of-range");
    }

    [Fact]
    public void Receipt_Sign_Verify_True()
    {
        var signedReq = TierCSceneRequestSigner.Sign(Unsigned(), D, E, N);
        var bytes = FixtureFrameBytes(signedReq.RequestHashBlake2b, 0);
        var receipt = TierCFrameReceiptSigner.Sign(
            TierCFrameReceiptSigner.Assemble(signedReq, 0, bytes, E, N), D, E, N);
        TierCFrameReceiptSigner.Verify(receipt, E, N).Should().BeTrue();
        receipt.FrameIndex.Should().Be(0);
        receipt.WidthPx.Should().Be(1920);
        receipt.HeightPx.Should().Be(1080);
        receipt.MimeType.Should().Be("image/png");
        receipt.RendererTag.Should().Be("blender-eevee-4.x");
        receipt.RequestHashBlake2b.Should().Be(signedReq.RequestHashBlake2b);
    }

    [Fact]
    public void Tamper_Each_Receipt_Field_Breaks_Verify()
    {
        var signedReq = TierCSceneRequestSigner.Sign(Unsigned(), D, E, N);
        var bytes = FixtureFrameBytes(signedReq.RequestHashBlake2b, 3);
        var receipt = TierCFrameReceiptSigner.Sign(
            TierCFrameReceiptSigner.Assemble(signedReq, 3, bytes, E, N), D, E, N);
        TierCFrameReceiptSigner.Verify(receipt with { RequestHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierCFrameReceiptSigner.Verify(receipt with { FrameIndex = 999 }, E, N).Should().BeFalse();
        TierCFrameReceiptSigner.Verify(receipt with { FrameBytesHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierCFrameReceiptSigner.Verify(receipt with { WidthPx = 7 }, E, N).Should().BeFalse();
        TierCFrameReceiptSigner.Verify(receipt with { HeightPx = 7 }, E, N).Should().BeFalse();
        TierCFrameReceiptSigner.Verify(receipt with { MimeType = "tampered" }, E, N).Should().BeFalse();
        TierCFrameReceiptSigner.Verify(receipt with { RendererTag = "tampered" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Is_Deterministic_For_Same_Inputs()
    {
        var signedReq = TierCSceneRequestSigner.Sign(Unsigned(), D, E, N);
        var bytes = FixtureFrameBytes(signedReq.RequestHashBlake2b, 5);
        var a = TierCFrameReceiptSigner.Sign(TierCFrameReceiptSigner.Assemble(signedReq, 5, bytes, E, N), D, E, N);
        var b = TierCFrameReceiptSigner.Sign(TierCFrameReceiptSigner.Assemble(signedReq, 5, bytes, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrameBytesHashBlake2b.Should().Be(b.FrameBytesHashBlake2b);
    }

    [Fact]
    public void Different_Frame_Index_Yields_Different_Receipt_Hash()
    {
        var signedReq = TierCSceneRequestSigner.Sign(Unsigned(), D, E, N);
        var bytesA = FixtureFrameBytes(signedReq.RequestHashBlake2b, 0);
        var bytesB = FixtureFrameBytes(signedReq.RequestHashBlake2b, 1);
        var a = TierCFrameReceiptSigner.Sign(TierCFrameReceiptSigner.Assemble(signedReq, 0, bytesA, E, N), D, E, N);
        var b = TierCFrameReceiptSigner.Sign(TierCFrameReceiptSigner.Assemble(signedReq, 1, bytesB, E, N), D, E, N);
        a.FrameBytesHashBlake2b.Should().NotBe(b.FrameBytesHashBlake2b);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }

    [Fact]
    public void Different_Frame_Bytes_Same_Index_Yield_Different_Receipt_Hash()
    {
        var signedReq = TierCSceneRequestSigner.Sign(Unsigned(), D, E, N);
        var a = TierCFrameReceiptSigner.Sign(
            TierCFrameReceiptSigner.Assemble(signedReq, 0, new byte[] { 1, 2, 3, 4 }, E, N), D, E, N);
        var b = TierCFrameReceiptSigner.Sign(
            TierCFrameReceiptSigner.Assemble(signedReq, 0, new byte[] { 9, 8, 7, 6 }, E, N), D, E, N);
        a.FrameBytesHashBlake2b.Should().NotBe(b.FrameBytesHashBlake2b);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }
}

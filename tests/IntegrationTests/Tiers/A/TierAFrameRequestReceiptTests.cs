// E1.T1 — Tier-A frame request + receipt v1 (KAN-226).
//
// Schema + signer + refusal-semantics surface for Tier-A real-frame
// renders. No live API call here — that is operator-boundary work
// gated behind RUN_TIER_A_REAL_LIVE=1 (T3+).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.A.V1.Frame;
using Xunit;

namespace IntegrationTests.Tiers.A;

[Trait("Phase", "Real-T1")]
public sealed class TierAFrameRequestReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierAFrameRequest UnsignedRequest() => new(
        Schema: TierAFrameRequest.SchemaTag,
        ShotId: "t02_devotional_s01",
        Prompt: "krishna at dawn, devotional, soft golden light",
        Seed: 42L,
        ModelTag: "gpt-image-1.5",
        WidthPx: 1024,
        HeightPx: 1024,
        RequestHashBlake2b: "",
        SignatureHex: "");

    [Fact]
    public void Request_Schema_RoundTrips()
    {
        var r = UnsignedRequest();
        r.Schema.Should().Be("cinema.tier.a.real.frame.request.v1");
        r.ShotId.Should().Be("t02_devotional_s01");
        r.ModelTag.Should().Be("gpt-image-1.5");
        r.WidthPx.Should().Be(1024);
        r.HeightPx.Should().Be(1024);
        r.Seed.Should().Be(42L);
    }

    [Fact]
    public void Request_Sign_Then_Verify_True()
    {
        var signed = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        signed.RequestHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        TierAFrameRequestSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Request_Tamper_Any_Field_Breaks_Verify()
    {
        var signed = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        TierAFrameRequestSigner.Verify(signed with { Prompt = "tampered" }, E, N).Should().BeFalse();
        TierAFrameRequestSigner.Verify(signed with { Seed = 43L }, E, N).Should().BeFalse();
        TierAFrameRequestSigner.Verify(signed with { ModelTag = "other" }, E, N).Should().BeFalse();
        TierAFrameRequestSigner.Verify(signed with { WidthPx = 512 }, E, N).Should().BeFalse();
        TierAFrameRequestSigner.Verify(signed with { ShotId = "other" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Request_Empty_Hash_Or_Sig_Verifies_False()
    {
        var signed = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        TierAFrameRequestSigner.Verify(signed with { RequestHashBlake2b = "" }, E, N).Should().BeFalse();
        TierAFrameRequestSigner.Verify(signed with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_Assemble_Refuses_Unsigned_Request()
    {
        var unsigned = UnsignedRequest();
        var bytes = Encoding.UTF8.GetBytes("fixture-frame-bytes");
        var act = () => TierAFrameReceiptSigner.Assemble(unsigned, bytes, "image/png", E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.frame.receipt.sign|request-unsigned");
    }

    [Fact]
    public void Receipt_Assemble_Then_Sign_Verify_True_And_Tamper_Breaks()
    {
        var signedReq = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var bytes = Encoding.UTF8.GetBytes("fixture-frame-bytes");
        var receipt = TierAFrameReceiptSigner.Sign(
            TierAFrameReceiptSigner.Assemble(signedReq, bytes, "image/png", E, N), D, E, N);

        receipt.Schema.Should().Be("cinema.tier.a.real.frame.receipt.v1");
        receipt.RequestHashBlake2b.Should().Be(signedReq.RequestHashBlake2b);
        receipt.MimeType.Should().Be("image/png");
        receipt.ModelTag.Should().Be("gpt-image-1.5");
        receipt.WidthPx.Should().Be(1024);
        receipt.HeightPx.Should().Be(1024);
        TierAFrameReceiptSigner.Verify(receipt, E, N).Should().BeTrue();

        TierAFrameReceiptSigner.Verify(receipt with { RequestHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierAFrameReceiptSigner.Verify(receipt with { FrameBytesHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierAFrameReceiptSigner.Verify(receipt with { MimeType = "image/jpeg" }, E, N).Should().BeFalse();
        TierAFrameReceiptSigner.Verify(receipt with { ModelTag = "other" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_Is_Deterministic_For_Same_Request_And_Bytes()
    {
        var signedReq = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var bytes = Encoding.UTF8.GetBytes("fixture-frame-bytes");
        var a = TierAFrameReceiptSigner.Sign(
            TierAFrameReceiptSigner.Assemble(signedReq, bytes, "image/png", E, N), D, E, N);
        var b = TierAFrameReceiptSigner.Sign(
            TierAFrameReceiptSigner.Assemble(signedReq, bytes, "image/png", E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrameBytesHashBlake2b.Should().Be(b.FrameBytesHashBlake2b);
    }

    [Fact]
    public void Different_Bytes_Yield_Different_Receipts()
    {
        var signedReq = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var a = TierAFrameReceiptSigner.Sign(
            TierAFrameReceiptSigner.Assemble(signedReq, Encoding.UTF8.GetBytes("frame-a"), "image/png", E, N), D, E, N);
        var b = TierAFrameReceiptSigner.Sign(
            TierAFrameReceiptSigner.Assemble(signedReq, Encoding.UTF8.GetBytes("frame-b"), "image/png", E, N), D, E, N);
        a.FrameBytesHashBlake2b.Should().NotBe(b.FrameBytesHashBlake2b);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }
}

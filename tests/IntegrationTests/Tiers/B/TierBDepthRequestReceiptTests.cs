// E2.B1 — Tier-B depth request + receipt (KAN-232).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.B.V1.Depth;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.B;

[Trait("Phase", "Real-B1")]
public sealed class TierBDepthRequestReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierBDepthRequest Unsigned() => new(
        Schema: TierBDepthRequest.SchemaTag,
        ShotId: "t04_s01",
        SourceImageHashBlake2b: Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes("source-image-fixture"), 32).Digest),
        ModelTag: "midas-v3.1-small",
        WidthPx: 1024, HeightPx: 576,
        Seed: 41L,
        RequestHashBlake2b: "", SignatureHex: "");

    private static byte[] FixtureDepthBytes(string requestHashHex, int widthPx, int heightPx)
    {
        // uint16 LE depth, one channel: width*height*2 bytes.
        // Honest fixture: not real depth — Blake2b-derived pattern.
        int count = widthPx * heightPx;
        var bytes = new byte[count * 2];
        int written = 0;
        int i = 0;
        while (written < bytes.Length)
        {
            var block = Blake2bHash.Hash(Encoding.UTF8.GetBytes($"fixture-depth:{requestHashHex}:{i}"), 32).Digest;
            int copy = Math.Min(block.Length, bytes.Length - written);
            Buffer.BlockCopy(block, 0, bytes, written, copy);
            written += copy;
            i++;
        }
        return bytes;
    }

    [Fact]
    public void Request_Sign_Verify_True()
    {
        var signed = TierBDepthRequestSigner.Sign(Unsigned(), D, E, N);
        TierBDepthRequestSigner.Verify(signed, E, N).Should().BeTrue();
        signed.RequestHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Tamper_Each_Request_Field_Breaks_Verify()
    {
        var signed = TierBDepthRequestSigner.Sign(Unsigned(), D, E, N);
        TierBDepthRequestSigner.Verify(signed with { ShotId = "t99_s99" }, E, N).Should().BeFalse();
        TierBDepthRequestSigner.Verify(signed with { SourceImageHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierBDepthRequestSigner.Verify(signed with { ModelTag = "tampered" }, E, N).Should().BeFalse();
        TierBDepthRequestSigner.Verify(signed with { WidthPx = 999 }, E, N).Should().BeFalse();
        TierBDepthRequestSigner.Verify(signed with { HeightPx = 999 }, E, N).Should().BeFalse();
        TierBDepthRequestSigner.Verify(signed with { Seed = 999L }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_Assemble_Refuses_Unsigned_Request()
    {
        var unsigned = Unsigned();
        Action act = () => TierBDepthReceiptSigner.Assemble(unsigned, new byte[1024], E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.depth.receipt.sign|request-unsigned");
    }

    [Fact]
    public void Receipt_Sign_Verify_True()
    {
        var signedReq = TierBDepthRequestSigner.Sign(Unsigned(), D, E, N);
        var bytes = FixtureDepthBytes(signedReq.RequestHashBlake2b, signedReq.WidthPx, signedReq.HeightPx);
        var receipt = TierBDepthReceiptSigner.Sign(
            TierBDepthReceiptSigner.Assemble(signedReq, bytes, E, N), D, E, N);
        TierBDepthReceiptSigner.Verify(receipt, E, N).Should().BeTrue();
        receipt.WidthPx.Should().Be(1024);
        receipt.HeightPx.Should().Be(576);
        receipt.MimeType.Should().Be("application/x-depth16");
        receipt.ModelTag.Should().Be("midas-v3.1-small");
        receipt.RequestHashBlake2b.Should().Be(signedReq.RequestHashBlake2b);
    }

    [Fact]
    public void Tamper_Each_Receipt_Field_Breaks_Verify()
    {
        var signedReq = TierBDepthRequestSigner.Sign(Unsigned(), D, E, N);
        var bytes = FixtureDepthBytes(signedReq.RequestHashBlake2b, signedReq.WidthPx, signedReq.HeightPx);
        var receipt = TierBDepthReceiptSigner.Sign(
            TierBDepthReceiptSigner.Assemble(signedReq, bytes, E, N), D, E, N);
        TierBDepthReceiptSigner.Verify(receipt with { RequestHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierBDepthReceiptSigner.Verify(receipt with { DepthMapBytesHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierBDepthReceiptSigner.Verify(receipt with { WidthPx = 999 }, E, N).Should().BeFalse();
        TierBDepthReceiptSigner.Verify(receipt with { HeightPx = 999 }, E, N).Should().BeFalse();
        TierBDepthReceiptSigner.Verify(receipt with { MimeType = "tampered" }, E, N).Should().BeFalse();
        TierBDepthReceiptSigner.Verify(receipt with { ModelTag = "tampered" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Is_Deterministic_For_Same_Inputs()
    {
        var signedReq = TierBDepthRequestSigner.Sign(Unsigned(), D, E, N);
        var bytes = FixtureDepthBytes(signedReq.RequestHashBlake2b, signedReq.WidthPx, signedReq.HeightPx);
        var a = TierBDepthReceiptSigner.Sign(TierBDepthReceiptSigner.Assemble(signedReq, bytes, E, N), D, E, N);
        var b = TierBDepthReceiptSigner.Sign(TierBDepthReceiptSigner.Assemble(signedReq, bytes, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.DepthMapBytesHashBlake2b.Should().Be(b.DepthMapBytesHashBlake2b);
    }

    [Fact]
    public void Different_Depth_Bytes_Yield_Different_Receipt_Hash()
    {
        var signedReq = TierBDepthRequestSigner.Sign(Unsigned(), D, E, N);
        var a = TierBDepthReceiptSigner.Sign(
            TierBDepthReceiptSigner.Assemble(signedReq, new byte[] { 1, 2, 3, 4 }, E, N), D, E, N);
        var b = TierBDepthReceiptSigner.Sign(
            TierBDepthReceiptSigner.Assemble(signedReq, new byte[] { 9, 8, 7, 6 }, E, N), D, E, N);
        a.DepthMapBytesHashBlake2b.Should().NotBe(b.DepthMapBytesHashBlake2b);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }

    [Fact]
    public void Fixture_Depth_Bytes_Have_Correct_Size()
    {
        var signedReq = TierBDepthRequestSigner.Sign(Unsigned(), D, E, N);
        var bytes = FixtureDepthBytes(signedReq.RequestHashBlake2b, signedReq.WidthPx, signedReq.HeightPx);
        bytes.Length.Should().Be(1024 * 576 * 2);
    }
}

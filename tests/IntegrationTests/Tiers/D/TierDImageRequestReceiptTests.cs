// E4.D1 — Tier-D image request + receipt v1 (KAN-244).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.D.V1.Image;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.D;

[Trait("Phase", "Real-D1")]
public sealed class TierDImageRequestReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierDImageRequest BuildReq(
        string panelId = "p01",
        string prompt = "krishna playing flute, painterly, golden hour",
        long seed = 91L,
        string modelTag = "sdxl-1.0-comfy",
        int steps = 30,
        long guidanceMicro = 7_500_000L) =>
        new(TierDImageRequest.SchemaTag, "t10_s01", panelId, prompt, "blurry, lowres", seed,
            modelTag, 1024, 1024, steps, guidanceMicro, "", "");

    private static byte[] FixtureBytes(string reqHash) =>
        Blake2bHash.Hash(Encoding.UTF8.GetBytes($"fixture-d-image:{reqHash}"), 32).Digest;

    [Fact]
    public void Sign_Verify_RoundTrip_On_Request()
    {
        var signed = TierDImageRequestSigner.Sign(BuildReq(), D, E, N);
        TierDImageRequestSigner.Verify(signed, E, N).Should().BeTrue();
        signed.Schema.Should().Be(TierDImageRequest.SchemaTag);
        signed.RequestHashBlake2b.Should().NotBeEmpty();
        signed.SignatureHex.Should().NotBeEmpty();
    }

    [Fact]
    public void Different_Seeds_Diverge_Request_Hash()
    {
        var a = TierDImageRequestSigner.Sign(BuildReq(seed: 1L), D, E, N);
        var b = TierDImageRequestSigner.Sign(BuildReq(seed: 2L), D, E, N);
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
    }

    [Fact]
    public void Different_Prompts_Diverge_Request_Hash()
    {
        var a = TierDImageRequestSigner.Sign(BuildReq(prompt: "alpha"), D, E, N);
        var b = TierDImageRequestSigner.Sign(BuildReq(prompt: "beta"), D, E, N);
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
    }

    [Fact]
    public void Different_Guidance_Diverges_Request_Hash()
    {
        var a = TierDImageRequestSigner.Sign(BuildReq(guidanceMicro: 5_000_000L), D, E, N);
        var b = TierDImageRequestSigner.Sign(BuildReq(guidanceMicro: 9_500_000L), D, E, N);
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
    }

    [Fact]
    public void Different_Steps_Or_ModelTag_Diverges_Request_Hash()
    {
        var a = TierDImageRequestSigner.Sign(BuildReq(steps: 20), D, E, N);
        var b = TierDImageRequestSigner.Sign(BuildReq(steps: 50), D, E, N);
        var c = TierDImageRequestSigner.Sign(BuildReq(modelTag: "sdxl-turbo-comfy"), D, E, N);
        a.RequestHashBlake2b.Should().NotBe(b.RequestHashBlake2b);
        a.RequestHashBlake2b.Should().NotBe(c.RequestHashBlake2b);
    }

    [Fact]
    public void Tampered_Request_Field_After_Sign_Breaks_Verify()
    {
        var signed = TierDImageRequestSigner.Sign(BuildReq(), D, E, N);
        var tampered = signed with { Prompt = "tampered" };
        TierDImageRequestSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_Assemble_Refuses_Unsigned_Request()
    {
        var unsigned = BuildReq();
        Action act = () => TierDImageReceiptSigner.Assemble(unsigned, new byte[16], E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.d.real.image.receipt.sign|request-unsigned");
    }

    [Fact]
    public void Receipt_Assemble_Sign_Verify_RoundTrip_Echoes_Request()
    {
        var req = TierDImageRequestSigner.Sign(BuildReq(), D, E, N);
        var bytes = FixtureBytes(req.RequestHashBlake2b);
        var receipt = TierDImageReceiptSigner.Sign(
            TierDImageReceiptSigner.Assemble(req, bytes, E, N), D, E, N);
        TierDImageReceiptSigner.Verify(receipt, E, N).Should().BeTrue();
        receipt.Schema.Should().Be(TierDImageReceipt.SchemaTag);
        receipt.RequestHashBlake2b.Should().Be(req.RequestHashBlake2b);
        receipt.WidthPx.Should().Be(req.WidthPx);
        receipt.HeightPx.Should().Be(req.HeightPx);
        receipt.MimeType.Should().Be(TierDImageReceipt.MimePng);
        receipt.ModelTag.Should().Be(req.ModelTag);
        receipt.ImageBytesHashBlake2b.Should()
            .Be(Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest));
    }

    [Fact]
    public void Receipt_Hash_Diverges_When_Image_Bytes_Differ()
    {
        var req = TierDImageRequestSigner.Sign(BuildReq(), D, E, N);
        var a = TierDImageReceiptSigner.Sign(TierDImageReceiptSigner.Assemble(req, new byte[] { 1, 2 }, E, N), D, E, N);
        var b = TierDImageReceiptSigner.Sign(TierDImageReceiptSigner.Assemble(req, new byte[] { 3, 4 }, E, N), D, E, N);
        a.ImageBytesHashBlake2b.Should().NotBe(b.ImageBytesHashBlake2b);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tampered_Receipt_Field_After_Sign_Breaks_Verify()
    {
        var req = TierDImageRequestSigner.Sign(BuildReq(), D, E, N);
        var receipt = TierDImageReceiptSigner.Sign(
            TierDImageReceiptSigner.Assemble(req, FixtureBytes(req.RequestHashBlake2b), E, N), D, E, N);
        var tampered = receipt with { ModelTag = "tampered" };
        TierDImageReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}

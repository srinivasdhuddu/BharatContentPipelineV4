// E4.D3 — Fixture Tier-D image producer (KAN-246).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.D.V1.Image;
using Xunit;

namespace IntegrationTests.Tiers.D;

[Trait("Phase", "Real-D3")]
public sealed class FixtureTierDImageProducerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierDImageRequest SignedRequest(long seed = 91L, string prompt = "krishna painterly") =>
        TierDImageRequestSigner.Sign(new TierDImageRequest(
            TierDImageRequest.SchemaTag, "t10_s01", "p01", prompt, "blurry", seed,
            "sdxl-1.0-comfy", 1024, 1024, 30, 7_500_000L, "", ""), D, E, N);

    [Fact]
    public void Produce_Signs_Receipt_That_Verifies()
    {
        var req = SignedRequest();
        var p = new FixtureTierDImageProducer().Produce(req, D, E, N);
        TierDImageReceiptSigner.Verify(p.SignedReceipt, E, N).Should().BeTrue();
        p.SignedReceipt.RequestHashBlake2b.Should().Be(req.RequestHashBlake2b);
        p.SignedReceipt.ModelTag.Should().Be(req.ModelTag);
        p.SignedReceipt.MimeType.Should().Be(TierDImageReceipt.MimePng);
        p.ImageBytes.Length.Should().Be(32);
    }

    [Fact]
    public void Determinism_Same_Request_Same_Output()
    {
        var req = SignedRequest();
        var a = new FixtureTierDImageProducer().Produce(req, D, E, N);
        var b = new FixtureTierDImageProducer().Produce(req, D, E, N);
        a.SignedReceipt.ReceiptHashBlake2b.Should().Be(b.SignedReceipt.ReceiptHashBlake2b);
        a.ImageBytes.ToArray().Should().Equal(b.ImageBytes.ToArray());
    }

    [Fact]
    public void Different_Seed_Diverges_Bytes_And_Receipt()
    {
        var a = new FixtureTierDImageProducer().Produce(SignedRequest(seed: 1L), D, E, N);
        var b = new FixtureTierDImageProducer().Produce(SignedRequest(seed: 2L), D, E, N);
        a.ImageBytes.ToArray().Should().NotEqual(b.ImageBytes.ToArray());
        a.SignedReceipt.ReceiptHashBlake2b.Should().NotBe(b.SignedReceipt.ReceiptHashBlake2b);
    }

    [Fact]
    public void Different_Prompt_Diverges_Bytes()
    {
        var a = new FixtureTierDImageProducer().Produce(SignedRequest(prompt: "alpha"), D, E, N);
        var b = new FixtureTierDImageProducer().Produce(SignedRequest(prompt: "beta"), D, E, N);
        a.ImageBytes.ToArray().Should().NotEqual(b.ImageBytes.ToArray());
    }

    [Fact]
    public void Refuses_Unsigned_Request()
    {
        var unsigned = SignedRequest() with { Prompt = "tampered" };
        Action act = () => new FixtureTierDImageProducer().Produce(unsigned, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.d.real.image.producer|request-unsigned");
    }

    [Fact]
    public void Producer_Output_Round_Trips_Through_Cache()
    {
        var req = SignedRequest();
        var p = new FixtureTierDImageProducer().Produce(req, D, E, N);
        var map = TierDImageCache.Store(TierDImageCache.Empty, req, p.SignedReceipt, p.ImageBytes.ToArray(), E, N);
        TierDImageCache.TryLookup(map, req.RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(p.SignedReceipt.ReceiptHashBlake2b);
    }

    [Fact]
    public void Implements_ITierDImageProducer()
    {
        ITierDImageProducer producer = new FixtureTierDImageProducer();
        var p = producer.Produce(SignedRequest(), D, E, N);
        TierDImageReceiptSigner.Verify(p.SignedReceipt, E, N).Should().BeTrue();
    }
}

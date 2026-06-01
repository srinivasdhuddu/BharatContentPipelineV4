// E2.B3 — Fixture Tier-B depth producer (KAN-234).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.B.V1.Depth;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.B;

[Trait("Phase", "Real-B3")]
public sealed class FixtureTierBDepthProducerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierBDepthRequest Signed(long seed = 41L, int w = 32, int h = 32)
        => TierBDepthRequestSigner.Sign(new TierBDepthRequest(
            Schema: TierBDepthRequest.SchemaTag,
            ShotId: "t04_s01",
            SourceImageHashBlake2b: Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes($"src:{seed}"), 32).Digest),
            ModelTag: "midas-v3.1-small",
            WidthPx: w, HeightPx: h,
            Seed: seed,
            RequestHashBlake2b: "", SignatureHex: ""), D, E, N);

    [Fact]
    public void Refuses_Unsigned_Request()
    {
        var unsigned = new TierBDepthRequest(
            TierBDepthRequest.SchemaTag, "x", new string('0', 64), "midas-v3.1-small",
            32, 32, 1L, "", "");
        var producer = new FixtureTierBDepthProducer();
        Action act = () => producer.Produce(unsigned, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.depth.producer|request-unsigned");
    }

    [Fact]
    public void Deterministic_For_Same_Signed_Request()
    {
        var req = Signed();
        var producer = new FixtureTierBDepthProducer();
        var a = producer.Produce(req, D, E, N);
        var b = producer.Produce(req, D, E, N);
        a.DepthBytes.SequenceEqual(b.DepthBytes).Should().BeTrue();
        a.SignedReceipt.ReceiptHashBlake2b.Should().Be(b.SignedReceipt.ReceiptHashBlake2b);
        a.SignedReceipt.SignatureHex.Should().Be(b.SignedReceipt.SignatureHex);
    }

    [Fact]
    public void Different_Seeds_Yield_Different_Outputs()
    {
        var producer = new FixtureTierBDepthProducer();
        var a = producer.Produce(Signed(seed: 1L), D, E, N);
        var b = producer.Produce(Signed(seed: 2L), D, E, N);
        a.SignedReceipt.DepthMapBytesHashBlake2b.Should().NotBe(b.SignedReceipt.DepthMapBytesHashBlake2b);
        a.SignedReceipt.ReceiptHashBlake2b.Should().NotBe(b.SignedReceipt.ReceiptHashBlake2b);
    }

    [Fact]
    public void Bytes_Length_Matches_Width_Times_Height_Times_Two()
    {
        var producer = new FixtureTierBDepthProducer();
        var prod = producer.Produce(Signed(w: 64, h: 48), D, E, N);
        prod.DepthBytes.Length.Should().Be(64 * 48 * 2);
    }

    [Fact]
    public void Bookkeeping_Is_Echoed_From_Request()
    {
        var producer = new FixtureTierBDepthProducer();
        var prod = producer.Produce(Signed(w: 33, h: 22), D, E, N);
        prod.SignedReceipt.WidthPx.Should().Be(33);
        prod.SignedReceipt.HeightPx.Should().Be(22);
        prod.SignedReceipt.ModelTag.Should().Be("midas-v3.1-small");
        prod.SignedReceipt.MimeType.Should().Be("application/x-depth16");
    }

    [Fact]
    public void Produced_Receipt_Verifies()
    {
        var producer = new FixtureTierBDepthProducer();
        var prod = producer.Produce(Signed(), D, E, N);
        TierBDepthReceiptSigner.Verify(prod.SignedReceipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Producer_To_Cache_RoundTrips()
    {
        var producer = new FixtureTierBDepthProducer();
        var req = Signed();
        var prod = producer.Produce(req, D, E, N);
        var map = TierBDepthCache.Store(TierBDepthCache.Empty, req, prod.SignedReceipt, prod.DepthBytes.ToArray(), E, N);
        TierBDepthCache.TryLookup(map, req.RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(prod.SignedReceipt.ReceiptHashBlake2b);
        entry.DepthBytes.Length.Should().Be(prod.DepthBytes.Length);
    }
}

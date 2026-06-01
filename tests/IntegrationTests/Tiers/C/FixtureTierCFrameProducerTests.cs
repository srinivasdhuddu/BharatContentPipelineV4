// E3.C3 — Fixture Tier-C frame producer (KAN-240).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.C.V1.Scene;
using Xunit;

namespace IntegrationTests.Tiers.C;

[Trait("Phase", "Real-C3")]
public sealed class FixtureTierCFrameProducerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierCSceneRequest Signed(long seed = 73L, int w = 64, int h = 64, int frameCount = 24)
        => TierCSceneRequestSigner.Sign(new TierCSceneRequest(
            Schema: TierCSceneRequest.SchemaTag,
            ShotId: "t07_s01",
            SceneId: $"scene-{seed}",
            Seed: seed,
            RendererTag: "blender-eevee-4.x",
            WidthPx: w, HeightPx: h,
            FrameCount: frameCount, FrameRate: 24,
            RequestHashBlake2b: "", SignatureHex: ""), D, E, N);

    [Fact]
    public void Refuses_Unsigned_Request()
    {
        var unsigned = new TierCSceneRequest(
            TierCSceneRequest.SchemaTag, "t", "s", 1L, "blender-eevee-4.x", 64, 64, 24, 24, "", "");
        var producer = new FixtureTierCFrameProducer();
        Action act = () => producer.Produce(unsigned, 0, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.producer|request-unsigned");
    }

    [Fact]
    public void Refuses_Frame_Index_Out_Of_Range()
    {
        var producer = new FixtureTierCFrameProducer();
        Action below = () => producer.Produce(Signed(), -1, D, E, N);
        below.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.producer|frame-index-out-of-range");
        Action above = () => producer.Produce(Signed(), 24, D, E, N);
        above.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.producer|frame-index-out-of-range");
    }

    [Fact]
    public void Deterministic_For_Same_Signed_Request_And_Index()
    {
        var req = Signed();
        var producer = new FixtureTierCFrameProducer();
        var a = producer.Produce(req, 7, D, E, N);
        var b = producer.Produce(req, 7, D, E, N);
        a.FrameBytes.SequenceEqual(b.FrameBytes).Should().BeTrue();
        a.SignedReceipt.ReceiptHashBlake2b.Should().Be(b.SignedReceipt.ReceiptHashBlake2b);
        a.SignedReceipt.SignatureHex.Should().Be(b.SignedReceipt.SignatureHex);
    }

    [Fact]
    public void Different_Frame_Indices_Yield_Different_Outputs()
    {
        var req = Signed();
        var producer = new FixtureTierCFrameProducer();
        var a = producer.Produce(req, 0, D, E, N);
        var b = producer.Produce(req, 1, D, E, N);
        a.SignedReceipt.FrameBytesHashBlake2b.Should().NotBe(b.SignedReceipt.FrameBytesHashBlake2b);
        a.SignedReceipt.ReceiptHashBlake2b.Should().NotBe(b.SignedReceipt.ReceiptHashBlake2b);
    }

    [Fact]
    public void Different_Seeds_Yield_Different_Outputs()
    {
        var producer = new FixtureTierCFrameProducer();
        var a = producer.Produce(Signed(seed: 1L), 0, D, E, N);
        var b = producer.Produce(Signed(seed: 2L), 0, D, E, N);
        a.SignedReceipt.FrameBytesHashBlake2b.Should().NotBe(b.SignedReceipt.FrameBytesHashBlake2b);
        a.SignedReceipt.ReceiptHashBlake2b.Should().NotBe(b.SignedReceipt.ReceiptHashBlake2b);
    }

    [Fact]
    public void Bookkeeping_Is_Echoed_From_Request()
    {
        var producer = new FixtureTierCFrameProducer();
        var prod = producer.Produce(Signed(w: 33, h: 22), 5, D, E, N);
        prod.SignedReceipt.WidthPx.Should().Be(33);
        prod.SignedReceipt.HeightPx.Should().Be(22);
        prod.SignedReceipt.RendererTag.Should().Be("blender-eevee-4.x");
        prod.SignedReceipt.MimeType.Should().Be("image/png");
        prod.SignedReceipt.FrameIndex.Should().Be(5);
    }

    [Fact]
    public void Produced_Receipt_Verifies()
    {
        var producer = new FixtureTierCFrameProducer();
        var prod = producer.Produce(Signed(), 3, D, E, N);
        TierCFrameReceiptSigner.Verify(prod.SignedReceipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Producer_To_Cache_RoundTrips()
    {
        var producer = new FixtureTierCFrameProducer();
        var req = Signed();
        var prod = producer.Produce(req, 2, D, E, N);
        var map = TierCFrameCache.Store(TierCFrameCache.Empty, req, prod.SignedReceipt, prod.FrameBytes.ToArray(), E, N);
        TierCFrameCache.TryLookup(map, req.RequestHashBlake2b, 2, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(prod.SignedReceipt.ReceiptHashBlake2b);
        entry.FrameBytes.Length.Should().Be(prod.FrameBytes.Length);
    }
}

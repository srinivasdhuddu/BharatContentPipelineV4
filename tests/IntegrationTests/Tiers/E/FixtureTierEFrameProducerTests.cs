// E5.H3 — Fixture Tier-E frame producer (KAN).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.E.V1.Scene;
using Xunit;

namespace IntegrationTests.Tiers.E;

[Trait("Phase", "Real-H3")]
public sealed class FixtureTierEFrameProducerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierESceneRequest SignedScene(long seed = 73L) =>
        TierESceneRequestSigner.Sign(new TierESceneRequest(
            TierESceneRequest.SchemaTag, "e13_s01", "scene-cycles-1", seed,
            "blender-cycles-4.x", 64, 64, 4, 24, 64, 8, "", ""), D, E, N);

    [Fact]
    public void Produce_Returns_Signed_Receipt_And_Verifies()
    {
        var scene = SignedScene();
        var p = new FixtureTierEFrameProducer().Produce(scene, 0, D, E, N);
        TierEFrameReceiptSigner.Verify(p.SignedReceipt, E, N).Should().BeTrue();
        p.FrameBytes.Length.Should().Be(32);
    }

    [Fact]
    public void Produce_Refuses_Unsigned_Request()
    {
        var scene = SignedScene() with { Seed = 999L };
        Action act = () => new FixtureTierEFrameProducer().Produce(scene, 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.producer|request-unsigned");
    }

    [Fact]
    public void Produce_Refuses_Negative_Index()
    {
        var scene = SignedScene();
        Action act = () => new FixtureTierEFrameProducer().Produce(scene, -1, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.producer|frame-index-out-of-range");
    }

    [Fact]
    public void Produce_Refuses_Index_Equal_To_FrameCount()
    {
        var scene = SignedScene();
        Action act = () => new FixtureTierEFrameProducer().Produce(scene, scene.FrameCount, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.tier.e.real.frame.producer|frame-index-out-of-range");
    }

    [Fact]
    public void Determinism_Twin_Produce_Same_Hash()
    {
        var scene = SignedScene();
        var a = new FixtureTierEFrameProducer().Produce(scene, 1, D, E, N);
        var b = new FixtureTierEFrameProducer().Produce(scene, 1, D, E, N);
        a.SignedReceipt.FrameBytesHashBlake2b.Should().Be(b.SignedReceipt.FrameBytesHashBlake2b);
    }

    [Fact]
    public void Different_FrameIndex_Different_Bytes()
    {
        var scene = SignedScene();
        var a = new FixtureTierEFrameProducer().Produce(scene, 0, D, E, N);
        var b = new FixtureTierEFrameProducer().Produce(scene, 1, D, E, N);
        a.SignedReceipt.FrameBytesHashBlake2b.Should().NotBe(b.SignedReceipt.FrameBytesHashBlake2b);
    }

    [Fact]
    public void Producer_Output_Roundtrips_Through_Cache()
    {
        var scene = SignedScene();
        var p = new FixtureTierEFrameProducer().Produce(scene, 2, D, E, N);
        var map = TierEFrameCache.Store(TierEFrameCache.Empty, scene, p.SignedReceipt, p.FrameBytes.ToArray(), E, N);
        TierEFrameCache.TryLookup(map, scene.RequestHashBlake2b, 2, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.Should().Be(p.SignedReceipt);
    }
}

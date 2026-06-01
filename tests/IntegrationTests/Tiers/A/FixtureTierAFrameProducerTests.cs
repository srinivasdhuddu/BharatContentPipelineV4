// E1.T3 — Fixture Tier-A frame producer (KAN-228).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.A.V1.Frame;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.A;

[Trait("Phase", "Real-T3")]
public sealed class FixtureTierAFrameProducerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierAFrameRequest UnsignedRequest(long seed = 42L) => new(
        Schema: TierAFrameRequest.SchemaTag,
        ShotId: "t02_s01",
        Prompt: "krishna at dawn",
        Seed: seed,
        ModelTag: "gpt-image-1.5",
        WidthPx: 1024,
        HeightPx: 1024,
        RequestHashBlake2b: "",
        SignatureHex: "");

    [Fact]
    public void Refuses_Unsigned_Request()
    {
        var p = new FixtureTierAFrameProducer();
        var act = () => p.Produce(UnsignedRequest(), D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.frame.producer|request-unsigned");
    }

    [Fact]
    public void Produces_Verifiable_Signed_Receipt()
    {
        var p = new FixtureTierAFrameProducer();
        var signed = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var prod = p.Produce(signed, D, E, N);
        TierAFrameReceiptSigner.Verify(prod.SignedReceipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Is_Deterministic_For_Same_Request()
    {
        var p = new FixtureTierAFrameProducer();
        var signed = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var a = p.Produce(signed, D, E, N);
        var b = p.Produce(signed, D, E, N);
        a.FrameBytes.ToArray().Should().BeEquivalentTo(b.FrameBytes.ToArray());
        a.SignedReceipt.ReceiptHashBlake2b.Should().Be(b.SignedReceipt.ReceiptHashBlake2b);
        a.SignedReceipt.FrameBytesHashBlake2b.Should().Be(b.SignedReceipt.FrameBytesHashBlake2b);
    }

    [Fact]
    public void Different_Requests_Produce_Different_Bytes()
    {
        var p = new FixtureTierAFrameProducer();
        var s1 = TierAFrameRequestSigner.Sign(UnsignedRequest(seed: 1L), D, E, N);
        var s2 = TierAFrameRequestSigner.Sign(UnsignedRequest(seed: 2L), D, E, N);
        var a = p.Produce(s1, D, E, N);
        var b = p.Produce(s2, D, E, N);
        a.FrameBytes.ToArray().Should().NotBeEquivalentTo(b.FrameBytes.ToArray());
        a.SignedReceipt.ReceiptHashBlake2b.Should().NotBe(b.SignedReceipt.ReceiptHashBlake2b);
    }

    [Fact]
    public void Receipt_Binds_Request_Hash_And_Bytes_Hash()
    {
        var p = new FixtureTierAFrameProducer();
        var signed = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var prod = p.Produce(signed, D, E, N);
        prod.SignedReceipt.RequestHashBlake2b.Should().Be(signed.RequestHashBlake2b);

        var actualBytesHash = Convert.ToHexString(Blake2bHash.Hash(prod.FrameBytes.ToArray(), 32).Digest);
        prod.SignedReceipt.FrameBytesHashBlake2b.Should().Be(actualBytesHash);
    }

    [Fact]
    public void Fixture_Bytes_Are_NonEmpty_And_Stable_Size()
    {
        var p = new FixtureTierAFrameProducer();
        var signed = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var prod = p.Produce(signed, D, E, N);
        // 64 iterations × 32-byte Blake2b-256 digest = 2048 bytes.
        prod.FrameBytes.Length.Should().Be(2048);
    }

    [Fact]
    public void Producer_Cache_Interop_RoundTrips()
    {
        var p = new FixtureTierAFrameProducer();
        var signed = TierAFrameRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var prod = p.Produce(signed, D, E, N);
        var map = TierAFrameCache.Store(
            TierAFrameCache.Empty, signed, prod.SignedReceipt, prod.FrameBytes.ToArray(), E, N);
        TierAFrameCache.TryLookup(map, signed.RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(prod.SignedReceipt.ReceiptHashBlake2b);
    }
}

// E1.T2 — Hash-keyed Tier-A frame cache (KAN-227).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.A.V1.Frame;
using Xunit;

namespace IntegrationTests.Tiers.A;

[Trait("Phase", "Real-T2")]
public sealed class TierAFrameCacheTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierAFrameRequest UnsignedRequest(string shotId = "t02_s01") => new(
        Schema: TierAFrameRequest.SchemaTag,
        ShotId: shotId,
        Prompt: "krishna at dawn",
        Seed: 42L,
        ModelTag: "gpt-image-1.5",
        WidthPx: 1024,
        HeightPx: 1024,
        RequestHashBlake2b: "",
        SignatureHex: "");

    private static (TierAFrameRequest req, TierAFrameReceipt rec, byte[] bytes) BuildSignedTuple(string shotId = "t02_s01", string body = "fixture-frame")
    {
        var req = TierAFrameRequestSigner.Sign(UnsignedRequest(shotId), D, E, N);
        var bytes = Encoding.UTF8.GetBytes(body);
        var rec = TierAFrameReceiptSigner.Sign(
            TierAFrameReceiptSigner.Assemble(req, bytes, "image/png", E, N), D, E, N);
        return (req, rec, bytes);
    }

    [Fact]
    public void Store_Then_Lookup_RoundTrips()
    {
        var (req, rec, bytes) = BuildSignedTuple();
        var map = TierAFrameCache.Store(TierAFrameCache.Empty, req, rec, bytes, E, N);
        TierAFrameCache.TryLookup(map, req.RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
        entry!.RequestHashBlake2b.Should().Be(req.RequestHashBlake2b);
        entry.FrameBytes.ToArray().Should().BeEquivalentTo(bytes);
        entry.Receipt.FrameBytesHashBlake2b.Should().Be(rec.FrameBytesHashBlake2b);
    }

    [Fact]
    public void Lookup_Miss_Returns_False()
    {
        TierAFrameCache.TryLookup(TierAFrameCache.Empty, new string('A', 64), E, N, out var entry).Should().BeFalse();
        entry.Should().BeNull();
    }

    [Fact]
    public void Store_Refuses_Unsigned_Request()
    {
        var unsigned = UnsignedRequest();
        var bytes = Encoding.UTF8.GetBytes("x");
        // Build a receipt against a signed request, but pass the unsigned one to Store.
        var signedReq = TierAFrameRequestSigner.Sign(unsigned, D, E, N);
        var rec = TierAFrameReceiptSigner.Sign(
            TierAFrameReceiptSigner.Assemble(signedReq, bytes, "image/png", E, N), D, E, N);
        var act = () => TierAFrameCache.Store(TierAFrameCache.Empty, unsigned, rec, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.frame.cache|request-unsigned");
    }

    [Fact]
    public void Store_Refuses_Unsigned_Receipt()
    {
        var (req, rec, bytes) = BuildSignedTuple();
        var unsignedReceipt = rec with { SignatureHex = "" };
        var act = () => TierAFrameCache.Store(TierAFrameCache.Empty, req, unsignedReceipt, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.frame.cache|receipt-unsigned");
    }

    [Fact]
    public void Store_Refuses_Request_Receipt_Hash_Mismatch()
    {
        var (reqA, _, _) = BuildSignedTuple("shot-a");
        var (_, recB, bytesB) = BuildSignedTuple("shot-b");
        var act = () => TierAFrameCache.Store(TierAFrameCache.Empty, reqA, recB, bytesB, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.frame.cache|request-receipt-hash-mismatch");
    }

    [Fact]
    public void Store_Refuses_Bytes_Hash_Mismatch()
    {
        var (req, rec, _) = BuildSignedTuple(body: "frame-a");
        var differentBytes = Encoding.UTF8.GetBytes("frame-b");
        var act = () => TierAFrameCache.Store(TierAFrameCache.Empty, req, rec, differentBytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.frame.cache|bytes-hash-mismatch");
    }

    [Fact]
    public void Lookup_Refuses_Tampered_Stored_Receipt()
    {
        var (req, rec, bytes) = BuildSignedTuple();
        var tamperedReceipt = rec with { ModelTag = "tampered" };
        var entry = new TierAFrameCacheEntry(req.RequestHashBlake2b, tamperedReceipt, ImmutableArray.Create(bytes));
        var map = TierAFrameCache.Empty.SetItem(req.RequestHashBlake2b, entry);
        TierAFrameCache.TryLookup(map, req.RequestHashBlake2b, E, N, out var got).Should().BeFalse();
        got.Should().BeNull();
    }

    [Fact]
    public void Lookup_Refuses_Tampered_Stored_Bytes()
    {
        var (req, rec, _) = BuildSignedTuple(body: "frame-a");
        var tamperedBytes = Encoding.UTF8.GetBytes("frame-b-tampered");
        var entry = new TierAFrameCacheEntry(req.RequestHashBlake2b, rec, ImmutableArray.Create(tamperedBytes));
        var map = TierAFrameCache.Empty.SetItem(req.RequestHashBlake2b, entry);
        TierAFrameCache.TryLookup(map, req.RequestHashBlake2b, E, N, out var got).Should().BeFalse();
        got.Should().BeNull();
    }

    [Fact]
    public void Store_Is_Deterministic_For_Same_Inputs()
    {
        var (req, rec, bytes) = BuildSignedTuple();
        var map1 = TierAFrameCache.Store(TierAFrameCache.Empty, req, rec, bytes, E, N);
        var map2 = TierAFrameCache.Store(TierAFrameCache.Empty, req, rec, bytes, E, N);
        map1.Keys.Should().BeEquivalentTo(map2.Keys);
        map1[req.RequestHashBlake2b].Receipt.ReceiptHashBlake2b
            .Should().Be(map2[req.RequestHashBlake2b].Receipt.ReceiptHashBlake2b);
    }
}

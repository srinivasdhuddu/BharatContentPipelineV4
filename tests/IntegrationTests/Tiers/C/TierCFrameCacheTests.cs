// E3.C2 — Tier-C frame cache (KAN-239).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.C.V1.Scene;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.C;

[Trait("Phase", "Real-C2")]
public sealed class TierCFrameCacheTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierCSceneRequest MakeRequest(long seed = 73L) => TierCSceneRequestSigner.Sign(
        new TierCSceneRequest(
            Schema: TierCSceneRequest.SchemaTag,
            ShotId: "t07_s01",
            SceneId: $"scene-{seed}",
            Seed: seed,
            RendererTag: "blender-eevee-4.x",
            WidthPx: 64,
            HeightPx: 64,
            FrameCount: 24,
            FrameRate: 24,
            RequestHashBlake2b: "",
            SignatureHex: ""),
        D, E, N);

    private static byte[] FixtureFrameBytes(string requestHashHex, int frameIndex) =>
        Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"fixture-tier-c-frame:{requestHashHex}:{frameIndex}"), 32).Digest;

    private static (TierCFrameReceipt rec, byte[] bytes) MakeReceipt(TierCSceneRequest req, int frameIndex)
    {
        var bytes = FixtureFrameBytes(req.RequestHashBlake2b, frameIndex);
        var rec = TierCFrameReceiptSigner.Sign(
            TierCFrameReceiptSigner.Assemble(req, frameIndex, bytes, E, N), D, E, N);
        return (rec, bytes);
    }

    [Fact]
    public void Store_Then_Lookup_RoundTrips()
    {
        var req = MakeRequest();
        var (rec, bytes) = MakeReceipt(req, 0);
        var map = TierCFrameCache.Store(TierCFrameCache.Empty, req, rec, bytes, E, N);
        TierCFrameCache.TryLookup(map, req.RequestHashBlake2b, 0, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(rec.ReceiptHashBlake2b);
        entry.FrameBytes.Length.Should().Be(bytes.Length);
        entry.FrameIndex.Should().Be(0);
    }

    [Fact]
    public void Distinct_Frame_Indices_Live_Side_By_Side()
    {
        var req = MakeRequest();
        var (rec0, bytes0) = MakeReceipt(req, 0);
        var (rec1, bytes1) = MakeReceipt(req, 1);
        var map = TierCFrameCache.Store(TierCFrameCache.Empty, req, rec0, bytes0, E, N);
        map = TierCFrameCache.Store(map, req, rec1, bytes1, E, N);
        TierCFrameCache.TryLookup(map, req.RequestHashBlake2b, 0, E, N, out var e0).Should().BeTrue();
        TierCFrameCache.TryLookup(map, req.RequestHashBlake2b, 1, E, N, out var e1).Should().BeTrue();
        e0!.Receipt.ReceiptHashBlake2b.Should().NotBe(e1!.Receipt.ReceiptHashBlake2b);
    }

    [Fact]
    public void Miss_Returns_False_And_Null_Entry()
    {
        TierCFrameCache.TryLookup(TierCFrameCache.Empty, new string('0', 64), 0, E, N, out var entry).Should().BeFalse();
        entry.Should().BeNull();
    }

    [Fact]
    public void Store_Refuses_Unsigned_Request()
    {
        var req = MakeRequest();
        var (rec, bytes) = MakeReceipt(req, 0);
        var tamperedReq = req with { ShotId = "tampered" };
        Action act = () => TierCFrameCache.Store(TierCFrameCache.Empty, tamperedReq, rec, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.cache|request-unsigned");
    }

    [Fact]
    public void Store_Refuses_Unsigned_Receipt()
    {
        var req = MakeRequest();
        var (rec, bytes) = MakeReceipt(req, 0);
        var tamperedReceipt = rec with { RendererTag = "tampered" };
        Action act = () => TierCFrameCache.Store(TierCFrameCache.Empty, req, tamperedReceipt, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.cache|receipt-unsigned");
    }

    [Fact]
    public void Store_Refuses_Request_Receipt_Hash_Mismatch()
    {
        var reqA = MakeRequest(seed: 1L);
        var reqB = MakeRequest(seed: 2L);
        var (recB, bytesB) = MakeReceipt(reqB, 0);
        Action act = () => TierCFrameCache.Store(TierCFrameCache.Empty, reqA, recB, bytesB, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.cache|request-receipt-hash-mismatch");
    }

    [Fact]
    public void Store_Refuses_Bytes_Hash_Mismatch()
    {
        var req = MakeRequest();
        var (rec, _) = MakeReceipt(req, 0);
        Action act = () => TierCFrameCache.Store(TierCFrameCache.Empty, req, rec, new byte[] { 1, 2, 3 }, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.c.real.frame.cache|bytes-hash-mismatch");
    }

    [Fact]
    public void Lookup_Detects_Tampered_Stored_Bytes()
    {
        var req = MakeRequest();
        var (rec, bytes) = MakeReceipt(req, 0);
        var map = TierCFrameCache.Store(TierCFrameCache.Empty, req, rec, bytes, E, N);
        var poisoned = map.SetItem(
            TierCFrameCache.KeyFor(req.RequestHashBlake2b, 0),
            new TierCFrameCacheEntry(req.RequestHashBlake2b, 0, rec, ImmutableArray.Create(new byte[] { 0xFF, 0xFE })));
        TierCFrameCache.TryLookup(poisoned, req.RequestHashBlake2b, 0, E, N, out _).Should().BeFalse();
    }

    [Fact]
    public void Lookup_Detects_Tampered_Stored_Receipt()
    {
        var req = MakeRequest();
        var (rec, bytes) = MakeReceipt(req, 0);
        var map = TierCFrameCache.Store(TierCFrameCache.Empty, req, rec, bytes, E, N);
        var poisoned = map.SetItem(
            TierCFrameCache.KeyFor(req.RequestHashBlake2b, 0),
            new TierCFrameCacheEntry(req.RequestHashBlake2b, 0, rec with { RendererTag = "tampered" }, ImmutableArray.Create(bytes)));
        TierCFrameCache.TryLookup(poisoned, req.RequestHashBlake2b, 0, E, N, out _).Should().BeFalse();
    }

    [Fact]
    public void Lookup_Of_Default_Bytes_Returns_False()
    {
        var req = MakeRequest();
        var (rec, _) = MakeReceipt(req, 0);
        var poisoned = TierCFrameCache.Empty.SetItem(
            TierCFrameCache.KeyFor(req.RequestHashBlake2b, 0),
            new TierCFrameCacheEntry(req.RequestHashBlake2b, 0, rec, default));
        TierCFrameCache.TryLookup(poisoned, req.RequestHashBlake2b, 0, E, N, out _).Should().BeFalse();
    }
}

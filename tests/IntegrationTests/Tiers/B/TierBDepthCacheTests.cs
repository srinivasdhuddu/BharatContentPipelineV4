// E2.B2 — Tier-B depth cache (KAN-233).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.B.V1.Depth;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.B;

[Trait("Phase", "Real-B2")]
public sealed class TierBDepthCacheTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static (TierBDepthRequest req, TierBDepthReceipt rec, byte[] bytes) MakeTriple(long seed = 41L)
    {
        var unsigned = new TierBDepthRequest(
            Schema: TierBDepthRequest.SchemaTag,
            ShotId: "t04_s01",
            SourceImageHashBlake2b: Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes($"src:{seed}"), 32).Digest),
            ModelTag: "midas-v3.1-small",
            WidthPx: 64, HeightPx: 64,
            Seed: seed,
            RequestHashBlake2b: "", SignatureHex: "");
        var req = TierBDepthRequestSigner.Sign(unsigned, D, E, N);
        // 64*64*2 = 8192 bytes deterministic fixture.
        var bytes = new byte[64 * 64 * 2];
        int written = 0; int i = 0;
        while (written < bytes.Length)
        {
            var block = Blake2bHash.Hash(Encoding.UTF8.GetBytes($"depth:{req.RequestHashBlake2b}:{i}"), 32).Digest;
            int copy = Math.Min(block.Length, bytes.Length - written);
            Buffer.BlockCopy(block, 0, bytes, written, copy);
            written += copy; i++;
        }
        var rec = TierBDepthReceiptSigner.Sign(
            TierBDepthReceiptSigner.Assemble(req, bytes, E, N), D, E, N);
        return (req, rec, bytes);
    }

    [Fact]
    public void Store_Then_Lookup_RoundTrips()
    {
        var (req, rec, bytes) = MakeTriple();
        var map = TierBDepthCache.Store(TierBDepthCache.Empty, req, rec, bytes, E, N);
        TierBDepthCache.TryLookup(map, req.RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(rec.ReceiptHashBlake2b);
        entry.DepthBytes.Length.Should().Be(bytes.Length);
    }

    [Fact]
    public void Miss_Returns_False_And_Null_Entry()
    {
        var map = TierBDepthCache.Empty;
        TierBDepthCache.TryLookup(map, new string('0', 64), E, N, out var entry).Should().BeFalse();
        entry.Should().BeNull();
    }

    [Fact]
    public void Store_Refuses_Unsigned_Request()
    {
        var (req, rec, bytes) = MakeTriple();
        var unsignedReq = req with { ShotId = "tampered" };
        Action act = () => TierBDepthCache.Store(TierBDepthCache.Empty, unsignedReq, rec, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.depth.cache|request-unsigned");
    }

    [Fact]
    public void Store_Refuses_Unsigned_Receipt()
    {
        var (req, rec, bytes) = MakeTriple();
        var tamperedReceipt = rec with { ModelTag = "tampered" };
        Action act = () => TierBDepthCache.Store(TierBDepthCache.Empty, req, tamperedReceipt, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.depth.cache|receipt-unsigned");
    }

    [Fact]
    public void Store_Refuses_Request_Receipt_Hash_Mismatch()
    {
        var (req, _, bytes) = MakeTriple(seed: 1L);
        var (_, rec2, _) = MakeTriple(seed: 2L);
        Action act = () => TierBDepthCache.Store(TierBDepthCache.Empty, req, rec2, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.depth.cache|request-receipt-hash-mismatch");
    }

    [Fact]
    public void Store_Refuses_Bytes_Hash_Mismatch()
    {
        var (req, rec, _) = MakeTriple();
        var differentBytes = new byte[] { 1, 2, 3, 4, 5 };
        Action act = () => TierBDepthCache.Store(TierBDepthCache.Empty, req, rec, differentBytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.b.real.depth.cache|bytes-hash-mismatch");
    }

    [Fact]
    public void Lookup_Detects_Tampered_Stored_Bytes()
    {
        var (req, rec, bytes) = MakeTriple();
        var map = TierBDepthCache.Store(TierBDepthCache.Empty, req, rec, bytes, E, N);
        // Substitute entry with tampered bytes.
        var tampered = new TierBDepthCacheEntry(
            req.RequestHashBlake2b,
            rec,
            ImmutableArray.Create(new byte[] { 0xFF, 0xFE }));
        var poisoned = map.SetItem(req.RequestHashBlake2b, tampered);
        TierBDepthCache.TryLookup(poisoned, req.RequestHashBlake2b, E, N, out _).Should().BeFalse();
    }

    [Fact]
    public void Lookup_Detects_Tampered_Stored_Receipt()
    {
        var (req, rec, bytes) = MakeTriple();
        var map = TierBDepthCache.Store(TierBDepthCache.Empty, req, rec, bytes, E, N);
        var poisoned = map.SetItem(req.RequestHashBlake2b,
            new TierBDepthCacheEntry(req.RequestHashBlake2b, rec with { ModelTag = "tampered" }, ImmutableArray.Create(bytes)));
        TierBDepthCache.TryLookup(poisoned, req.RequestHashBlake2b, E, N, out _).Should().BeFalse();
    }

    [Fact]
    public void Lookup_Of_Default_Bytes_Returns_False()
    {
        var (req, rec, _) = MakeTriple();
        var poisoned = TierBDepthCache.Empty.SetItem(req.RequestHashBlake2b,
            new TierBDepthCacheEntry(req.RequestHashBlake2b, rec, default));
        TierBDepthCache.TryLookup(poisoned, req.RequestHashBlake2b, E, N, out _).Should().BeFalse();
    }
}

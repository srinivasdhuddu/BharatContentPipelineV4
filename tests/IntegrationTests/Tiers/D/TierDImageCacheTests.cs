// E4.D2 — Hash-keyed Tier-D image cache (KAN-245).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.D.V1.Image;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests.Tiers.D;

[Trait("Phase", "Real-D2")]
public sealed class TierDImageCacheTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierDImageRequest SignedRequest(long seed = 91L) =>
        TierDImageRequestSigner.Sign(new TierDImageRequest(
            TierDImageRequest.SchemaTag, "t10_s01", "p01",
            "krishna painterly", "blurry", seed,
            "sdxl-1.0-comfy", 1024, 1024, 30, 7_500_000L, "", ""), D, E, N);

    private static (TierDImageReceipt Receipt, byte[] Bytes) SignedReceipt(TierDImageRequest req)
    {
        var bytes = Blake2bHash.Hash(Encoding.UTF8.GetBytes($"fixture-d:{req.RequestHashBlake2b}"), 32).Digest;
        var receipt = TierDImageReceiptSigner.Sign(
            TierDImageReceiptSigner.Assemble(req, bytes, E, N), D, E, N);
        return (receipt, bytes);
    }

    [Fact]
    public void Empty_Cache_Returns_Miss()
    {
        TierDImageCache.TryLookup(TierDImageCache.Empty, "deadbeef", E, N, out var entry).Should().BeFalse();
        entry.Should().BeNull();
    }

    [Fact]
    public void Store_Then_TryLookup_RoundTrips_Image()
    {
        var req = SignedRequest();
        var (r, bytes) = SignedReceipt(req);
        var map = TierDImageCache.Store(TierDImageCache.Empty, req, r, bytes, E, N);
        TierDImageCache.TryLookup(map, req.RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
        entry!.Receipt.ReceiptHashBlake2b.Should().Be(r.ReceiptHashBlake2b);
        entry.ImageBytes.Length.Should().Be(bytes.Length);
    }

    [Fact]
    public void Store_Refuses_Unsigned_Request()
    {
        var req = SignedRequest();
        var (r, bytes) = SignedReceipt(req);
        var tampered = req with { Prompt = "tampered" };
        Action act = () => TierDImageCache.Store(TierDImageCache.Empty, tampered, r, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.d.real.image.cache|request-unsigned");
    }

    [Fact]
    public void Store_Refuses_Unsigned_Receipt()
    {
        var req = SignedRequest();
        var (r, bytes) = SignedReceipt(req);
        var tamperedR = r with { ModelTag = "tampered" };
        Action act = () => TierDImageCache.Store(TierDImageCache.Empty, req, tamperedR, bytes, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.d.real.image.cache|receipt-unsigned");
    }

    [Fact]
    public void Store_Refuses_Request_Receipt_Hash_Mismatch()
    {
        var reqA = SignedRequest(seed: 1L);
        var reqB = SignedRequest(seed: 2L);
        var (rA, bytesA) = SignedReceipt(reqA);
        Action act = () => TierDImageCache.Store(TierDImageCache.Empty, reqB, rA, bytesA, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.d.real.image.cache|request-receipt-hash-mismatch");
    }

    [Fact]
    public void Store_Refuses_Bytes_Hash_Mismatch()
    {
        var req = SignedRequest();
        var (r, _) = SignedReceipt(req);
        Action act = () => TierDImageCache.Store(TierDImageCache.Empty, req, r, new byte[] { 9, 9, 9 }, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.d.real.image.cache|bytes-hash-mismatch");
    }

    [Fact]
    public void TryLookup_Refuses_Tampered_Stored_Receipt()
    {
        var req = SignedRequest();
        var (r, bytes) = SignedReceipt(req);
        var map = TierDImageCache.Store(TierDImageCache.Empty, req, r, bytes, E, N);
        var bad = map.SetItem(req.RequestHashBlake2b,
            new TierDImageCacheEntry(req.RequestHashBlake2b, r with { ModelTag = "tampered" }, System.Collections.Immutable.ImmutableArray.Create(bytes)));
        TierDImageCache.TryLookup(bad, req.RequestHashBlake2b, E, N, out var entry).Should().BeFalse();
        entry.Should().BeNull();
    }

    [Fact]
    public void TryLookup_Refuses_Tampered_Stored_Bytes()
    {
        var req = SignedRequest();
        var (r, bytes) = SignedReceipt(req);
        var map = TierDImageCache.Store(TierDImageCache.Empty, req, r, bytes, E, N);
        var bad = map.SetItem(req.RequestHashBlake2b,
            new TierDImageCacheEntry(req.RequestHashBlake2b, r,
                System.Collections.Immutable.ImmutableArray.Create(new byte[] { 1, 2, 3 })));
        TierDImageCache.TryLookup(bad, req.RequestHashBlake2b, E, N, out var entry).Should().BeFalse();
        entry.Should().BeNull();
    }

    [Fact]
    public void TryLookup_Refuses_Default_Stored_Bytes()
    {
        var req = SignedRequest();
        var (r, bytes) = SignedReceipt(req);
        var map = TierDImageCache.Store(TierDImageCache.Empty, req, r, bytes, E, N);
        var bad = map.SetItem(req.RequestHashBlake2b,
            new TierDImageCacheEntry(req.RequestHashBlake2b, r, default));
        TierDImageCache.TryLookup(bad, req.RequestHashBlake2b, E, N, out _).Should().BeFalse();
    }
}

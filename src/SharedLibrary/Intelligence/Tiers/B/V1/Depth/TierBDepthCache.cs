// Bharat Cinema OS Â· E2.B2 â€” Hash-keyed Tier B depth cache.
//
// Pure-static, immutable, in-memory. Mirrors TierAFrameCache.
// Keyed by RequestHashBlake2b. Refuses to store anything whose
// signed surface fails verify or whose receipt-bytes-hash does
// not match Blake2b of the supplied bytes. On read, re-verifies
// the stored receipt and re-hashes the stored bytes.

using System;
using System.Collections.Immutable;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.B.V1.Depth;

public static class TierBDepthCache
{
    public const string Ns = "cinema.tier.b.real.depth.cache";

    public static ImmutableDictionary<string, TierBDepthCacheEntry> Empty =>
        ImmutableDictionary<string, TierBDepthCacheEntry>.Empty;

    public static ImmutableDictionary<string, TierBDepthCacheEntry> Store(
        ImmutableDictionary<string, TierBDepthCacheEntry> map,
        TierBDepthRequest signedRequest,
        TierBDepthReceipt signedReceipt,
        byte[] depthBytes,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(signedReceipt);
        ArgumentNullException.ThrowIfNull(depthBytes);

        if (!TierBDepthRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (!TierBDepthReceiptSigner.Verify(signedReceipt, eExp, n))
            throw new InvalidOperationException(Reason("receipt-unsigned"));
        if (!string.Equals(signedRequest.RequestHashBlake2b, signedReceipt.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("request-receipt-hash-mismatch"));

        var bytesHashHex = Convert.ToHexString(Blake2bHash.Hash(depthBytes, 32).Digest);
        if (!string.Equals(bytesHashHex, signedReceipt.DepthMapBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("bytes-hash-mismatch"));

        var entry = new TierBDepthCacheEntry(
            RequestHashBlake2b: signedRequest.RequestHashBlake2b,
            Receipt: signedReceipt,
            DepthBytes: ImmutableArray.Create(depthBytes));

        return map.SetItem(signedRequest.RequestHashBlake2b, entry);
    }

    public static bool TryLookup(
        ImmutableDictionary<string, TierBDepthCacheEntry> map,
        string requestHashBlake2b,
        BigInteger eExp,
        BigInteger n,
        out TierBDepthCacheEntry? entry)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(requestHashBlake2b);
        entry = null;
        if (!map.TryGetValue(requestHashBlake2b, out var found)) return false;
        if (found is null) return false;
        if (!TierBDepthReceiptSigner.Verify(found.Receipt, eExp, n)) return false;
        if (found.DepthBytes.IsDefault) return false;

        var bytes = found.DepthBytes.ToArray();
        var bytesHashHex = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
        if (!string.Equals(bytesHashHex, found.Receipt.DepthMapBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        entry = found;
        return true;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

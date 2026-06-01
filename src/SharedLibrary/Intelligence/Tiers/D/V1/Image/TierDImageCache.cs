// Bharat Cinema OS · E4.D2 — Hash-keyed Tier-D image cache.
//
// Pure-static, immutable in-memory map keyed by RequestHashBlake2b.
// Mirrors TierAFrameCache. Refuses unsigned upstream and
// request/receipt or bytes hash mismatch. On read, re-verifies and
// re-hashes so a tampered cache cannot serve fake images.

using System;
using System.Collections.Immutable;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Image;

public static class TierDImageCache
{
    public const string Ns = "cinema.tier.d.real.image.cache";

    public static ImmutableDictionary<string, TierDImageCacheEntry> Empty =>
        ImmutableDictionary<string, TierDImageCacheEntry>.Empty;

    public static ImmutableDictionary<string, TierDImageCacheEntry> Store(
        ImmutableDictionary<string, TierDImageCacheEntry> map,
        TierDImageRequest signedRequest,
        TierDImageReceipt signedReceipt,
        byte[] imageBytes,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(signedReceipt);
        ArgumentNullException.ThrowIfNull(imageBytes);

        if (!TierDImageRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (!TierDImageReceiptSigner.Verify(signedReceipt, eExp, n))
            throw new InvalidOperationException(Reason("receipt-unsigned"));
        if (!string.Equals(signedRequest.RequestHashBlake2b, signedReceipt.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("request-receipt-hash-mismatch"));

        var bytesHashHex = Convert.ToHexString(Blake2bHash.Hash(imageBytes, 32).Digest);
        if (!string.Equals(bytesHashHex, signedReceipt.ImageBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("bytes-hash-mismatch"));

        var entry = new TierDImageCacheEntry(
            RequestHashBlake2b: signedRequest.RequestHashBlake2b,
            Receipt: signedReceipt,
            ImageBytes: ImmutableArray.Create(imageBytes));

        return map.SetItem(signedRequest.RequestHashBlake2b, entry);
    }

    public static bool TryLookup(
        ImmutableDictionary<string, TierDImageCacheEntry> map,
        string requestHashBlake2b,
        BigInteger eExp,
        BigInteger n,
        out TierDImageCacheEntry? entry)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(requestHashBlake2b);
        entry = null;
        if (!map.TryGetValue(requestHashBlake2b, out var found)) return false;
        if (found is null) return false;
        if (!TierDImageReceiptSigner.Verify(found.Receipt, eExp, n)) return false;
        if (found.ImageBytes.IsDefault) return false;

        var bytes = found.ImageBytes.ToArray();
        var bytesHashHex = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
        if (!string.Equals(bytesHashHex, found.Receipt.ImageBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        entry = found;
        return true;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

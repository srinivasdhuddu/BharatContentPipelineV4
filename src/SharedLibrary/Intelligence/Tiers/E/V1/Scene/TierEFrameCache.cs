// Bharat Cinema OS · E5.H2 — Hash-keyed Tier-E frame cache.
//
// Pure-static, immutable, in-memory. Mirrors TierCFrameCache.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Scene;

public static class TierEFrameCache
{
    public const string Ns = "cinema.tier.e.real.frame.cache";

    public static ImmutableDictionary<string, TierEFrameCacheEntry> Empty =>
        ImmutableDictionary<string, TierEFrameCacheEntry>.Empty;

    public static string KeyFor(string requestHashBlake2b, int frameIndex) =>
        $"{requestHashBlake2b}:{frameIndex.ToString(CultureInfo.InvariantCulture)}";

    public static ImmutableDictionary<string, TierEFrameCacheEntry> Store(
        ImmutableDictionary<string, TierEFrameCacheEntry> map,
        TierESceneRequest signedRequest,
        TierEFrameReceipt signedReceipt,
        byte[] frameBytes,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(signedReceipt);
        ArgumentNullException.ThrowIfNull(frameBytes);

        if (!TierESceneRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (!TierEFrameReceiptSigner.Verify(signedReceipt, eExp, n))
            throw new InvalidOperationException(Reason("receipt-unsigned"));
        if (!string.Equals(signedRequest.RequestHashBlake2b, signedReceipt.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("request-receipt-hash-mismatch"));
        if (signedReceipt.FrameIndex < 0 || signedReceipt.FrameIndex >= signedRequest.FrameCount)
            throw new InvalidOperationException(Reason("frame-index-mismatch"));

        var bytesHashHex = Convert.ToHexString(Blake2bHash.Hash(frameBytes, 32).Digest);
        if (!string.Equals(bytesHashHex, signedReceipt.FrameBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("bytes-hash-mismatch"));

        var entry = new TierEFrameCacheEntry(
            RequestHashBlake2b: signedRequest.RequestHashBlake2b,
            FrameIndex: signedReceipt.FrameIndex,
            Receipt: signedReceipt,
            FrameBytes: ImmutableArray.Create(frameBytes));

        return map.SetItem(KeyFor(signedRequest.RequestHashBlake2b, signedReceipt.FrameIndex), entry);
    }

    public static bool TryLookup(
        ImmutableDictionary<string, TierEFrameCacheEntry> map,
        string requestHashBlake2b,
        int frameIndex,
        BigInteger eExp,
        BigInteger n,
        out TierEFrameCacheEntry? entry)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(requestHashBlake2b);
        entry = null;
        if (!map.TryGetValue(KeyFor(requestHashBlake2b, frameIndex), out var found)) return false;
        if (found is null) return false;
        if (!TierEFrameReceiptSigner.Verify(found.Receipt, eExp, n)) return false;
        if (found.FrameBytes.IsDefault) return false;

        var bytes = found.FrameBytes.ToArray();
        var bytesHashHex = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
        if (!string.Equals(bytesHashHex, found.Receipt.FrameBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        entry = found;
        return true;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

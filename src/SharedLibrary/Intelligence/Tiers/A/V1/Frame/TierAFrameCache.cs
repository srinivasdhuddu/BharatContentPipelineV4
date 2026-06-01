// Bharat Cinema OS Â· E1.T2 â€” Hash-keyed Tier A frame cache.
//
// Pure-static, immutable, in-memory. Keyed by RequestHashBlake2b.
// Refuses to store anything whose signed surface fails verify or
// whose receipt-bytes-hash does not match Blake2b of the supplied
// bytes. On read, re-verifies the stored receipt and re-hashes the
// stored bytes so a tampered cache cannot serve fake frames.

using System;
using System.Collections.Immutable;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public static class TierAFrameCache
{
    public const string Ns = "cinema.tier.a.real.frame.cache";

    public static ImmutableDictionary<string, TierAFrameCacheEntry> Empty =>
        ImmutableDictionary<string, TierAFrameCacheEntry>.Empty;

    /// <summary>
    /// Validate the (request, receipt, bytes) tuple and store it
    /// under the request hash. Returns a new immutable map.
    /// Refusals throw InvalidOperationException with a Ns-stamped
    /// reason.
    /// </summary>
    public static ImmutableDictionary<string, TierAFrameCacheEntry> Store(
        ImmutableDictionary<string, TierAFrameCacheEntry> map,
        TierAFrameRequest signedRequest,
        TierAFrameReceipt signedReceipt,
        byte[] frameBytes,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(signedReceipt);
        ArgumentNullException.ThrowIfNull(frameBytes);

        if (!TierAFrameRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (!TierAFrameReceiptSigner.Verify(signedReceipt, eExp, n))
            throw new InvalidOperationException(Reason("receipt-unsigned"));
        if (!string.Equals(signedRequest.RequestHashBlake2b, signedReceipt.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("request-receipt-hash-mismatch"));

        var bytesHashHex = Convert.ToHexString(Blake2bHash.Hash(frameBytes, 32).Digest);
        if (!string.Equals(bytesHashHex, signedReceipt.FrameBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("bytes-hash-mismatch"));

        var entry = new TierAFrameCacheEntry(
            RequestHashBlake2b: signedRequest.RequestHashBlake2b,
            Receipt: signedReceipt,
            FrameBytes: ImmutableArray.Create(frameBytes));

        return map.SetItem(signedRequest.RequestHashBlake2b, entry);
    }

    /// <summary>
    /// Look up an entry. Returns false if missing OR if the stored
    /// receipt fails verify OR if the stored bytes hash differs from
    /// the receipt's frame-bytes hash (tamper).
    /// </summary>
    public static bool TryLookup(
        ImmutableDictionary<string, TierAFrameCacheEntry> map,
        string requestHashBlake2b,
        BigInteger eExp,
        BigInteger n,
        out TierAFrameCacheEntry? entry)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(requestHashBlake2b);
        entry = null;
        if (!map.TryGetValue(requestHashBlake2b, out var found)) return false;
        if (found is null) return false;
        if (!TierAFrameReceiptSigner.Verify(found.Receipt, eExp, n)) return false;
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

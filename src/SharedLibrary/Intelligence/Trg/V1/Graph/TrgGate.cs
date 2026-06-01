// Bharat Cinema OS · N14 sub-step N14.7 · TrgGate.
//
// Single family audit signal: "cinema.trg|composition-violation".
//
// Validate(merkle, bundles): merkle.Verify + all bundles.Verify +
// CompositionId binding + TileCount match + rebuilt TilesCsv
// ordinal-equals merkle.TilesCsv.
// ValidateSlice(slice): slice.Verify.
// ValidateRefusal(refusal): refusal.Verify.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Trg.V1.Graph;

public static class TrgGate
{
    public const string Ns          = "cinema.trg.gate";
    public const string FamilyNs    = "cinema.trg";
    public const string AuditDetail = "composition-violation";

    public static void Validate(
        TrgCompositionMerkle           merkle,
        IReadOnlyList<TileInputBundle> signedBundles,
        BigInteger                     eExp,
        BigInteger                     n)
    {
        if (merkle is null || signedBundles is null)
            throw new InvalidOperationException(Violation());

        if (!TrgCompositionMerkleSigner.Verify(merkle, eExp, n))
            throw new InvalidOperationException(Violation());

        if (signedBundles.Count == 0 || merkle.TileCount != signedBundles.Count)
            throw new InvalidOperationException(Violation());

        foreach (var b in signedBundles)
        {
            if (b is null) throw new InvalidOperationException(Violation());
            if (!TileInputBundleSigner.Verify(b, eExp, n))
                throw new InvalidOperationException(Violation());
            if (!string.Equals(b.CompositionId, merkle.CompositionId, StringComparison.Ordinal))
                throw new InvalidOperationException(Violation());
        }

        string rebuiltCsv;
        try
        {
            rebuiltCsv = TrgCompositionMerkleSigner.BuildTilesCsv(merkle.CompositionId, signedBundles);
        }
        catch
        {
            throw new InvalidOperationException(Violation());
        }

        if (!string.Equals(rebuiltCsv, merkle.TilesCsv, StringComparison.Ordinal))
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateSlice(
        TrgTileSlice slice,
        BigInteger   eExp,
        BigInteger   n)
    {
        if (slice is null) throw new InvalidOperationException(Violation());
        if (!TrgTileSliceSigner.Verify(slice, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    public static void ValidateRefusal(
        TrgRefusalRecord refusal,
        BigInteger       eExp,
        BigInteger       n)
    {
        if (refusal is null) throw new InvalidOperationException(Violation());
        if (!TrgRefusalRecordSigner.Verify(refusal, eExp, n))
            throw new InvalidOperationException(Violation());
    }

    private static string Violation() => $"{FamilyNs}|{AuditDetail}";
}

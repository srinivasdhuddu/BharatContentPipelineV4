// Bharat Cinema OS · N14 sub-step N14.3 · TrgCompositionMerkle + signer.
//
// Merkle roll-up over signed TileInputBundle list, ordered by
// (TileY, TileX) ascending. CompositionHashBlake2b = Blake2b of
// canonical concat. Charter Rule 13 honoured.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Trg.V1.Graph;

public sealed record TrgCompositionMerkle(
    string Schema,
    string CompositionId,
    int    TileCount,
    string TilesCsv,
    string CompositionHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.trg.merkle.v1";
}

public static class TrgCompositionMerkleSigner
{
    public const string Ns = "cinema.trg.merkle";

    public static string BuildTilesCsv(
        string                            compositionId,
        IReadOnlyList<TileInputBundle>    signedBundles)
    {
        ArgumentNullException.ThrowIfNull(signedBundles);
        if (signedBundles.Count == 0)
            throw new InvalidOperationException(Reason("tiles-list-empty"));

        var seen = new HashSet<(int, int)>();
        foreach (var b in signedBundles)
        {
            if (!string.Equals(b.CompositionId, compositionId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("tiles-composition-mismatch"));
            if (string.IsNullOrEmpty(b.BundleHashBlake2b))
                throw new InvalidOperationException(Reason("tiles-bundle-unsigned"));
            if (!seen.Add((b.TileX, b.TileY)))
                throw new InvalidOperationException(Reason("tiles-coord-duplicate"));
        }

        var ordered = signedBundles
            .OrderBy(b => b.TileY)
            .ThenBy(b  => b.TileX)
            .Select(b => string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}",
                b.TileX, b.TileY, b.BundleHashBlake2b));
        return string.Join(";", ordered);
    }

    public static TrgCompositionMerkle Assemble(
        string                            compositionId,
        IReadOnlyList<TileInputBundle>    signedBundles)
    {
        if (string.IsNullOrWhiteSpace(compositionId))
            throw new InvalidOperationException(Reason("composition-id-empty"));
        ArgumentNullException.ThrowIfNull(signedBundles);
        if (signedBundles.Count <= 0)
            throw new InvalidOperationException(Reason("tile-count-non-positive"));

        var csv = BuildTilesCsv(compositionId, signedBundles);
        if (string.IsNullOrEmpty(csv))
            throw new InvalidOperationException(Reason("tiles-csv-empty"));

        return new TrgCompositionMerkle(
            Schema:                 TrgCompositionMerkle.SchemaTag,
            CompositionId:          compositionId,
            TileCount:              signedBundles.Count,
            TilesCsv:               csv,
            CompositionHashBlake2b: "",
            SignatureHex:           "");
    }

    public static byte[] ComputeCompositionHashInput(TrgCompositionMerkle m)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < m.CompositionId.Length; i++) ms.WriteByte((byte)m.CompositionId[i]);
        ms.WriteByte(0x00);
        WriteBE4(ms, m.TileCount);
        for (var i = 0; i < m.TilesCsv.Length; i++)      ms.WriteByte((byte)m.TilesCsv[i]);
        return ms.ToArray();
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static byte[] CanonicalJson(TrgCompositionMerkle m)
    {
        var stripped = m with { CompositionHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false, PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static TrgCompositionMerkle Sign(TrgCompositionMerkle m, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var compHash = Convert.ToHexString(Blake2bHash.Hash(ComputeCompositionHashInput(m), 32).Digest);
        var withComp = m with { CompositionHashBlake2b = compHash, SignatureHex = "" };
        var bytes    = CanonicalJson(withComp);
        var hash     = Blake2bHash.Hash(bytes, 32);
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig      = RsaModularSign.Sign(msg, d, n);
        return withComp with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(TrgCompositionMerkle m, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (string.IsNullOrEmpty(m.CompositionHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex))           return false;
        var compHash = Convert.ToHexString(Blake2bHash.Hash(ComputeCompositionHashInput(m), 32).Digest);
        if (!string.Equals(compHash, m.CompositionHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

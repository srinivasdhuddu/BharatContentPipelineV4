// Bharat Cinema OS · N14 sub-step N14.2 · TrgTileSlice + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Trg.V1.Graph;

public sealed record TrgTileSlice(
    string Schema,
    string CompositionId,
    int    TileX,
    int    TileY,
    string InputBundleHashBlake2b,
    int    SampleByteCount,
    string ReasonTraceCsv,
    string SliceHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.trg.slice.v1";
}

public static class TrgTileSliceSigner
{
    public const string Ns = "cinema.trg.slice";

    public static TrgTileSlice Assemble(
        string compositionId,
        int    tileX,
        int    tileY,
        string inputBundleHashBlake2b,
        int    sampleByteCount,
        string reasonTraceCsv)
    {
        if (string.IsNullOrWhiteSpace(compositionId))           throw new InvalidOperationException(Reason("composition-id-empty"));
        if (tileX < 0 || tileX > TileInputBundle.MaxTileCoord)  throw new InvalidOperationException(Reason("tile-x-out-of-range"));
        if (tileY < 0 || tileY > TileInputBundle.MaxTileCoord)  throw new InvalidOperationException(Reason("tile-y-out-of-range"));
        if (string.IsNullOrEmpty(inputBundleHashBlake2b))       throw new InvalidOperationException(Reason("input-bundle-hash-empty"));
        if (sampleByteCount <= 0)                               throw new InvalidOperationException(Reason("sample-byte-count-non-positive"));
        if (string.IsNullOrEmpty(reasonTraceCsv))               throw new InvalidOperationException(Reason("reason-trace-csv-empty"));

        return new TrgTileSlice(
            Schema:                 TrgTileSlice.SchemaTag,
            CompositionId:          compositionId,
            TileX:                  tileX,
            TileY:                  tileY,
            InputBundleHashBlake2b: inputBundleHashBlake2b,
            SampleByteCount:        sampleByteCount,
            ReasonTraceCsv:         reasonTraceCsv,
            SliceHashBlake2b:       "",
            SignatureHex:           "");
    }

    public static byte[] ComputeSliceHashInput(TrgTileSlice s)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < s.CompositionId.Length; i++)             ms.WriteByte((byte)s.CompositionId[i]);
        ms.WriteByte(0x00);
        WriteBE4(ms, s.TileX);
        WriteBE4(ms, s.TileY);
        for (var i = 0; i < s.InputBundleHashBlake2b.Length; i++)    ms.WriteByte((byte)s.InputBundleHashBlake2b[i]);
        ms.WriteByte(0x00);
        WriteBE4(ms, s.SampleByteCount);
        for (var i = 0; i < s.ReasonTraceCsv.Length; i++)            ms.WriteByte((byte)s.ReasonTraceCsv[i]);
        return ms.ToArray();
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static byte[] CanonicalJson(TrgTileSlice s)
    {
        var stripped = s with { SliceHashBlake2b = "", SignatureHex = "" };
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

    public static TrgTileSlice Sign(TrgTileSlice s, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var sliceHash = Convert.ToHexString(Blake2bHash.Hash(ComputeSliceHashInput(s), 32).Digest);
        var withSlice = s with { SliceHashBlake2b = sliceHash, SignatureHex = "" };
        var bytes     = CanonicalJson(withSlice);
        var hash      = Blake2bHash.Hash(bytes, 32);
        var msg       = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig       = RsaModularSign.Sign(msg, d, n);
        return withSlice with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(TrgTileSlice s, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (string.IsNullOrEmpty(s.SliceHashBlake2b)) return false;
        if (string.IsNullOrEmpty(s.SignatureHex))     return false;
        var sliceHash = Convert.ToHexString(Blake2bHash.Hash(ComputeSliceHashInput(s), 32).Digest);
        if (!string.Equals(sliceHash, s.SliceHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var bytes = CanonicalJson(s);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

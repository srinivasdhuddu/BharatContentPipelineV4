// Bharat Cinema OS · N14 sub-step N14.4 · TrgRefusalRecord + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Trg.V1.Graph;

public sealed record TrgRefusalRecord(
    string Schema,
    string CompositionRef,
    int    TileX,
    int    TileY,
    string RefusalReason,
    string RecordHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.trg.refusal.v1";
}

public static class TrgRefusalRecordSigner
{
    public const string Ns = "cinema.trg.refusal";

    public static TrgRefusalRecord Assemble(
        string compositionRef,
        int    tileX,
        int    tileY,
        string refusalReason)
    {
        if (string.IsNullOrWhiteSpace(compositionRef)) throw new InvalidOperationException(Reason("composition-ref-empty"));
        if (tileX < 0 || tileX > TileInputBundle.MaxTileCoord) throw new InvalidOperationException(Reason("tile-x-out-of-range"));
        if (tileY < 0 || tileY > TileInputBundle.MaxTileCoord) throw new InvalidOperationException(Reason("tile-y-out-of-range"));
        if (string.IsNullOrWhiteSpace(refusalReason))  throw new InvalidOperationException(Reason("refusal-reason-empty"));
        return new TrgRefusalRecord(
            Schema:            TrgRefusalRecord.SchemaTag,
            CompositionRef:    compositionRef,
            TileX:             tileX,
            TileY:             tileY,
            RefusalReason:     refusalReason,
            RecordHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(TrgRefusalRecord r)
    {
        var stripped = r with { RecordHashBlake2b = "", SignatureHex = "" };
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

    public static TrgRefusalRecord Sign(TrgRefusalRecord r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RecordHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(TrgRefusalRecord r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RecordHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RecordHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

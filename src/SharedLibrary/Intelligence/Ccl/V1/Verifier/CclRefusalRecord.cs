// Bharat Cinema OS · N16 sub-step N16.6 · CclRefusalRecord + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public sealed record CclRefusalRecord(
    string Schema,
    string CompositionRef,
    string Axis,
    string RefusalReason,
    string RecordHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ccl.refusal.v1";
}

public static class CclRefusalRecordSigner
{
    public const string Ns = "cinema.ccl.refusal";

    public static CclRefusalRecord Assemble(
        string compositionRef,
        string axis,
        string refusalReason)
    {
        if (string.IsNullOrWhiteSpace(compositionRef)) throw new InvalidOperationException(Reason("composition-ref-empty"));
        if (string.IsNullOrWhiteSpace(axis))           throw new InvalidOperationException(Reason("axis-empty"));
        if (string.IsNullOrWhiteSpace(refusalReason))  throw new InvalidOperationException(Reason("refusal-reason-empty"));
        return new CclRefusalRecord(
            Schema:            CclRefusalRecord.SchemaTag,
            CompositionRef:    compositionRef,
            Axis:              axis,
            RefusalReason:     refusalReason,
            RecordHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(CclRefusalRecord r)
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

    public static CclRefusalRecord Sign(CclRefusalRecord r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(CclRefusalRecord r, BigInteger eExp, BigInteger n)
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

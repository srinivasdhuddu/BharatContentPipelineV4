// Bharat Cinema OS · N13 sub-step N13.5 · CasRefusalRecord + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cas.V1.Shader;

public sealed record CasRefusalRecord(
    string Schema,
    string MaterialRef,
    string NativityLane,
    string RefusalReason,
    string RecordHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cas.refusal.v1";
}

public static class CasRefusalRecordSigner
{
    public const string Ns = "cinema.cas.refusal";

    public static CasRefusalRecord Assemble(
        string materialRef,
        string nativityLane,
        string refusalReason)
    {
        if (string.IsNullOrWhiteSpace(materialRef))   throw new InvalidOperationException(Reason("material-ref-empty"));
        if (string.IsNullOrWhiteSpace(nativityLane))  throw new InvalidOperationException(Reason("nativity-lane-empty"));
        if (string.IsNullOrWhiteSpace(refusalReason)) throw new InvalidOperationException(Reason("refusal-reason-empty"));
        return new CasRefusalRecord(
            Schema:            CasRefusalRecord.SchemaTag,
            MaterialRef:       materialRef,
            NativityLane:      nativityLane,
            RefusalReason:     refusalReason,
            RecordHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(CasRefusalRecord r)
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

    public static CasRefusalRecord Sign(CasRefusalRecord r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(CasRefusalRecord r, BigInteger eExp, BigInteger n)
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

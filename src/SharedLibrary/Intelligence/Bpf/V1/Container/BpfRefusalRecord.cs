// Bharat Cinema OS · N11 sub-step N11.5 · BpfRefusalRecord + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bpf.V1.Container;

public sealed record BpfRefusalRecord(
    string Schema,
    string IntermediateRefName,
    string RefusalReason,
    string RecordHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bpf.refusal.v1";
}

public static class BpfRefusalRecordSigner
{
    public const string Ns = "cinema.bpf.refusal";

    public static BpfRefusalRecord Assemble(
        string intermediateRefName,
        string refusalReason)
    {
        if (string.IsNullOrWhiteSpace(intermediateRefName)) throw new InvalidOperationException(Reason("intermediate-ref-empty"));
        if (string.IsNullOrWhiteSpace(refusalReason))       throw new InvalidOperationException(Reason("refusal-reason-empty"));

        return new BpfRefusalRecord(
            Schema:              BpfRefusalRecord.SchemaTag,
            IntermediateRefName: intermediateRefName,
            RefusalReason:       refusalReason,
            RecordHashBlake2b:   "",
            SignatureHex:        "");
    }

    private static byte[] CanonicalJson(BpfRefusalRecord r)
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

    public static BpfRefusalRecord Sign(BpfRefusalRecord r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(BpfRefusalRecord r, BigInteger eExp, BigInteger n)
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

// Bharat Cinema OS · N17 sub-step N17.6 · BuRefusalRecord + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bu.V1.Upscaler;

public sealed record BuRefusalRecord(
    string Schema,
    string JobRef,
    string Kernel,
    string RefusalReason,
    string RecordHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bu.refusal.v1";
}

public static class BuRefusalRecordSigner
{
    public const string Ns = "cinema.bu.refusal";

    public static BuRefusalRecord Assemble(string jobRef, string kernel, string refusalReason)
    {
        if (string.IsNullOrWhiteSpace(jobRef))        throw new InvalidOperationException(Reason("job-ref-empty"));
        if (string.IsNullOrWhiteSpace(kernel))        throw new InvalidOperationException(Reason("kernel-empty"));
        if (string.IsNullOrWhiteSpace(refusalReason)) throw new InvalidOperationException(Reason("refusal-reason-empty"));
        return new BuRefusalRecord(
            Schema:            BuRefusalRecord.SchemaTag,
            JobRef:            jobRef,
            Kernel:            kernel,
            RefusalReason:     refusalReason,
            RecordHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(BuRefusalRecord r)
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

    public static BuRefusalRecord Sign(BuRefusalRecord r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(BuRefusalRecord r, BigInteger eExp, BigInteger n)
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

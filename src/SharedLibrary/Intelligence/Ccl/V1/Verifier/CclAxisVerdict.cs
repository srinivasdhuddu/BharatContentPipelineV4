// Bharat Cinema OS · N16 sub-step N16.4 · CclAxisVerdict + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public sealed record CclAxisVerdict(
    string Schema,
    string CompositionRef,
    int    SampleIndex,
    string Axis,
    int    ExpectedValueBp,
    int    ObservedValueBp,
    int    ToleranceBp,
    int    AbsDeltaBp,
    bool   Pass,
    string ReasonTraceTag,
    string VerdictHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ccl.verdict.v1";
}

public static class CclAxisVerdictSigner
{
    public const string Ns = "cinema.ccl.verdict";

    public static CclAxisVerdict Assemble(
        string compositionRef,
        int    sampleIndex,
        string axis,
        int    expectedValueBp,
        int    observedValueBp,
        int    toleranceBp,
        int    absDeltaBp,
        bool   pass,
        string reasonTraceTag)
    {
        if (string.IsNullOrWhiteSpace(compositionRef))        throw new InvalidOperationException(Reason("composition-ref-empty"));
        if (sampleIndex < 0)                                  throw new InvalidOperationException(Reason("sample-index-negative"));
        if (!CclVerificationAxes.IsAxis(axis))                throw new InvalidOperationException(Reason("axis-not-in-catalogue"));
        if (string.IsNullOrEmpty(reasonTraceTag))             throw new InvalidOperationException(Reason("reason-trace-tag-empty"));
        return new CclAxisVerdict(
            Schema:             CclAxisVerdict.SchemaTag,
            CompositionRef:     compositionRef,
            SampleIndex:        sampleIndex,
            Axis:               axis,
            ExpectedValueBp:    expectedValueBp,
            ObservedValueBp:    observedValueBp,
            ToleranceBp:        toleranceBp,
            AbsDeltaBp:         absDeltaBp,
            Pass:               pass,
            ReasonTraceTag:     reasonTraceTag,
            VerdictHashBlake2b: "",
            SignatureHex:       "");
    }

    private static byte[] CanonicalJson(CclAxisVerdict v)
    {
        var stripped = v with { VerdictHashBlake2b = "", SignatureHex = "" };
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

    public static CclAxisVerdict Sign(CclAxisVerdict v, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(v);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return v with
        {
            VerdictHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CclAxisVerdict v, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(v);
        if (string.IsNullOrEmpty(v.VerdictHashBlake2b)) return false;
        if (string.IsNullOrEmpty(v.SignatureHex))       return false;
        var bytes = CanonicalJson(v);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), v.VerdictHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + v.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

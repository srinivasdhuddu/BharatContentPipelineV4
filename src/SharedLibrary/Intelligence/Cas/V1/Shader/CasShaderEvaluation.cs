// Bharat Cinema OS · N13 sub-step N13.4 · CasShaderEvaluation + signer.
//
// Signed shader-evaluation receipt. Charter Rule 13:
// `SampleCount`, `HighlightIntensityHashBlake2b` — NO
// `pixel`/`frame`/`video` substrings on signed surfaces.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cas.V1.Shader;

public sealed record CasShaderEvaluation(
    string Schema,
    string MaterialHashBlake2b,
    string NativityLane,
    long   Seed,
    int    SampleCount,
    string ReasonTraceCsv,
    string HighlightIntensityHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cas.evaluation.v1";
}

public static class CasShaderEvaluationSigner
{
    public const string Ns = "cinema.cas.evaluation";

    public static CasShaderEvaluation Assemble(
        string materialHashBlake2b,
        string nativityLane,
        long   seed,
        int    sampleCount,
        string reasonTraceCsv,
        string highlightIntensityHashBlake2b)
    {
        if (string.IsNullOrEmpty(materialHashBlake2b))            throw new InvalidOperationException(Reason("material-hash-empty"));
        if (!CasNativityLanes.IsLane(nativityLane))               throw new InvalidOperationException(Reason("nativity-lane-not-in-catalogue"));
        if (sampleCount <= 0)                                     throw new InvalidOperationException(Reason("sample-count-non-positive"));
        if (string.IsNullOrEmpty(reasonTraceCsv))                 throw new InvalidOperationException(Reason("reason-trace-csv-empty"));
        if (string.IsNullOrEmpty(highlightIntensityHashBlake2b))  throw new InvalidOperationException(Reason("highlight-hash-empty"));

        return new CasShaderEvaluation(
            Schema:                        CasShaderEvaluation.SchemaTag,
            MaterialHashBlake2b:           materialHashBlake2b,
            NativityLane:                  nativityLane,
            Seed:                          seed,
            SampleCount:                   sampleCount,
            ReasonTraceCsv:                reasonTraceCsv,
            HighlightIntensityHashBlake2b: highlightIntensityHashBlake2b,
            BundleHashBlake2b:             "",
            SignatureHex:                  "");
    }

    public static byte[] ComputeBundleHashInput(CasShaderEvaluation e)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < e.MaterialHashBlake2b.Length; i++)           ms.WriteByte((byte)e.MaterialHashBlake2b[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < e.NativityLane.Length; i++)                  ms.WriteByte((byte)e.NativityLane[i]);
        ms.WriteByte(0x00);
        WriteBE8(ms, e.Seed);
        WriteBE4(ms, e.SampleCount);
        for (var i = 0; i < e.HighlightIntensityHashBlake2b.Length; i++) ms.WriteByte((byte)e.HighlightIntensityHashBlake2b[i]);
        return ms.ToArray();
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static void WriteBE8(MemoryStream ms, long v)
    {
        ms.WriteByte((byte)((v >> 56) & 0xFF));
        ms.WriteByte((byte)((v >> 48) & 0xFF));
        ms.WriteByte((byte)((v >> 40) & 0xFF));
        ms.WriteByte((byte)((v >> 32) & 0xFF));
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static byte[] CanonicalJson(CasShaderEvaluation e)
    {
        var stripped = e with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static CasShaderEvaluation Sign(CasShaderEvaluation e, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bundleHash = Convert.ToHexString(Blake2bHash.Hash(ComputeBundleHashInput(e), 32).Digest);
        var withBundle = e with { BundleHashBlake2b = bundleHash, SignatureHex = "" };
        var bytes      = CanonicalJson(withBundle);
        var hash       = Blake2bHash.Hash(bytes, 32);
        var msg        = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig        = RsaModularSign.Sign(msg, d, n);
        return withBundle with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(CasShaderEvaluation e, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (string.IsNullOrEmpty(e.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(e.SignatureHex))      return false;
        var bundleHash = Convert.ToHexString(Blake2bHash.Hash(ComputeBundleHashInput(e), 32).Digest);
        if (!string.Equals(bundleHash, e.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var bytes = CanonicalJson(e);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + e.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

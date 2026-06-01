// Bharat Cinema OS · N16 sub-step N16.5 · CclVerificationReport + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public sealed record CclVerificationReport(
    string Schema,
    string CompositionRef,
    int    SampleCount,
    int    AxisCount,
    int    VerdictCount,
    int    PassCount,
    int    FailCount,
    bool   OverallPass,
    long   Seed,
    string VerdictsCsv,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ccl.report.v1";
}

public static class CclVerificationReportSigner
{
    public const string Ns = "cinema.ccl.report";

    public static CclVerificationReport Assemble(
        string compositionRef,
        int    sampleCount,
        int    axisCount,
        int    verdictCount,
        int    passCount,
        int    failCount,
        bool   overallPass,
        long   seed,
        string verdictsCsv)
    {
        if (string.IsNullOrWhiteSpace(compositionRef)) throw new InvalidOperationException(Reason("composition-ref-empty"));
        if (sampleCount < 0)                           throw new InvalidOperationException(Reason("sample-count-negative"));
        if (axisCount   < 0)                           throw new InvalidOperationException(Reason("axis-count-negative"));
        if (verdictCount < 0)                          throw new InvalidOperationException(Reason("verdict-count-negative"));
        if (passCount   < 0 || failCount < 0)          throw new InvalidOperationException(Reason("pass-fail-count-negative"));
        if (passCount + failCount != verdictCount)     throw new InvalidOperationException(Reason("pass-fail-sum-mismatch"));
        if (string.IsNullOrEmpty(verdictsCsv))         throw new InvalidOperationException(Reason("verdicts-csv-empty"));
        return new CclVerificationReport(
            Schema:            CclVerificationReport.SchemaTag,
            CompositionRef:    compositionRef,
            SampleCount:       sampleCount,
            AxisCount:         axisCount,
            VerdictCount:      verdictCount,
            PassCount:         passCount,
            FailCount:         failCount,
            OverallPass:       overallPass,
            Seed:              seed,
            VerdictsCsv:       verdictsCsv,
            BundleHashBlake2b: "",
            SignatureHex:      "");
    }

    public static byte[] ComputeBundleHashInput(CclVerificationReport r)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < r.CompositionRef.Length; i++) ms.WriteByte((byte)r.CompositionRef[i]);
        ms.WriteByte(0x00);
        WriteBE4(ms, r.SampleCount);
        WriteBE4(ms, r.AxisCount);
        WriteBE4(ms, r.VerdictCount);
        WriteBE4(ms, r.PassCount);
        WriteBE4(ms, r.FailCount);
        ms.WriteByte((byte)(r.OverallPass ? 0x01 : 0x00));
        WriteBE8(ms, r.Seed);
        for (var i = 0; i < r.VerdictsCsv.Length; i++)    ms.WriteByte((byte)r.VerdictsCsv[i]);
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

    private static byte[] CanonicalJson(CclVerificationReport r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static CclVerificationReport Sign(CclVerificationReport r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bundleHash = Convert.ToHexString(Blake2bHash.Hash(ComputeBundleHashInput(r), 32).Digest);
        var withBundle = r with { BundleHashBlake2b = bundleHash, SignatureHex = "" };
        var bytes      = CanonicalJson(withBundle);
        var hash       = Blake2bHash.Hash(bytes, 32);
        var msg        = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig        = RsaModularSign.Sign(msg, d, n);
        return withBundle with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(CclVerificationReport r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bundleHash = Convert.ToHexString(Blake2bHash.Hash(ComputeBundleHashInput(r), 32).Digest);
        if (!string.Equals(bundleHash, r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

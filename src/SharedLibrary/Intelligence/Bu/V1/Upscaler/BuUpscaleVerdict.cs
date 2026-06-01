// Bharat Cinema OS · N17 sub-step N17.4 · BuUpscaleVerdict + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bu.V1.Upscaler;

public sealed record BuUpscaleVerdict(
    string Schema,
    string JobRef,
    int    SampleIndex,
    string Kernel,
    int    ExpectedTargetWidth,
    int    ExpectedTargetHeight,
    int    ActualTargetWidth,
    int    ActualTargetHeight,
    bool   Pass,
    string ReasonTraceTag,
    string VerdictHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bu.verdict.v1";
}

public static class BuUpscaleVerdictSigner
{
    public const string Ns = "cinema.bu.verdict";

    public static BuUpscaleVerdict Assemble(
        string jobRef,
        int    sampleIndex,
        string kernel,
        int    expectedTargetWidth,
        int    expectedTargetHeight,
        int    actualTargetWidth,
        int    actualTargetHeight,
        bool   pass,
        string reasonTraceTag)
    {
        if (string.IsNullOrWhiteSpace(jobRef))        throw new InvalidOperationException(Reason("job-ref-empty"));
        if (sampleIndex < 0)                          throw new InvalidOperationException(Reason("sample-index-negative"));
        if (!BuUpscaleKernels.IsKernel(kernel))       throw new InvalidOperationException(Reason("kernel-not-in-catalogue"));
        if (string.IsNullOrEmpty(reasonTraceTag))     throw new InvalidOperationException(Reason("reason-trace-tag-empty"));
        return new BuUpscaleVerdict(
            Schema:               BuUpscaleVerdict.SchemaTag,
            JobRef:               jobRef,
            SampleIndex:          sampleIndex,
            Kernel:               kernel,
            ExpectedTargetWidth:  expectedTargetWidth,
            ExpectedTargetHeight: expectedTargetHeight,
            ActualTargetWidth:    actualTargetWidth,
            ActualTargetHeight:   actualTargetHeight,
            Pass:                 pass,
            ReasonTraceTag:       reasonTraceTag,
            VerdictHashBlake2b:   "",
            SignatureHex:         "");
    }

    private static byte[] CanonicalJson(BuUpscaleVerdict v)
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

    public static BuUpscaleVerdict Sign(BuUpscaleVerdict v, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(BuUpscaleVerdict v, BigInteger eExp, BigInteger n)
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

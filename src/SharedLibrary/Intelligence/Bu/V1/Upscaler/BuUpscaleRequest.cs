// Bharat Cinema OS · N17 sub-step N17.2 · BuUpscaleRequest + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bu.V1.Upscaler;

public sealed record BuUpscaleRequest(
    string Schema,
    string JobRef,
    int    SampleIndex,
    string SourceRef,
    int    SourceWidth,
    int    SourceHeight,
    int    TargetWidth,
    int    TargetHeight,
    int    ScaleFactorBp,
    string Kernel,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bu.request.v1";
}

public static class BuUpscaleRequestSigner
{
    public const string Ns = "cinema.bu.request";

    public static BuUpscaleRequest Assemble(
        string jobRef,
        int    sampleIndex,
        string sourceRef,
        int    sourceWidth,
        int    sourceHeight,
        int    targetWidth,
        int    targetHeight,
        int    scaleFactorBp,
        string kernel)
    {
        if (string.IsNullOrWhiteSpace(jobRef))     throw new InvalidOperationException(Reason("job-ref-empty"));
        if (sampleIndex < 0)                       throw new InvalidOperationException(Reason("sample-index-negative"));
        if (string.IsNullOrWhiteSpace(sourceRef))  throw new InvalidOperationException(Reason("source-ref-empty"));
        if (sourceWidth  <= 0)                     throw new InvalidOperationException(Reason("source-width-non-positive"));
        if (sourceHeight <= 0)                     throw new InvalidOperationException(Reason("source-height-non-positive"));
        if (targetWidth  <= 0)                     throw new InvalidOperationException(Reason("target-width-non-positive"));
        if (targetHeight <= 0)                     throw new InvalidOperationException(Reason("target-height-non-positive"));
        if (scaleFactorBp <= 0)                    throw new InvalidOperationException(Reason("scale-factor-non-positive"));
        if (scaleFactorBp > 1_000_000)             throw new InvalidOperationException(Reason("scale-factor-too-large"));
        if (!BuUpscaleKernels.IsKernel(kernel))    throw new InvalidOperationException(Reason("kernel-not-in-catalogue"));
        return new BuUpscaleRequest(
            Schema:             BuUpscaleRequest.SchemaTag,
            JobRef:             jobRef,
            SampleIndex:        sampleIndex,
            SourceRef:          sourceRef,
            SourceWidth:        sourceWidth,
            SourceHeight:       sourceHeight,
            TargetWidth:        targetWidth,
            TargetHeight:       targetHeight,
            ScaleFactorBp:      scaleFactorBp,
            Kernel:             kernel,
            RequestHashBlake2b: "",
            SignatureHex:       "");
    }

    private static byte[] CanonicalJson(BuUpscaleRequest r)
    {
        var stripped = r with { RequestHashBlake2b = "", SignatureHex = "" };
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

    public static BuUpscaleRequest Sign(BuUpscaleRequest r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RequestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BuUpscaleRequest r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RequestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

// Bharat Cinema OS · N17 sub-step N17.3 · BuUpscaleOutcome + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bu.V1.Upscaler;

public sealed record BuUpscaleOutcome(
    string Schema,
    string JobRef,
    int    SampleIndex,
    string TargetRef,
    int    ActualTargetWidth,
    int    ActualTargetHeight,
    string OutcomeHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bu.outcome.v1";
}

public static class BuUpscaleOutcomeSigner
{
    public const string Ns = "cinema.bu.outcome";

    public static BuUpscaleOutcome Assemble(
        string jobRef,
        int    sampleIndex,
        string targetRef,
        int    actualTargetWidth,
        int    actualTargetHeight)
    {
        if (string.IsNullOrWhiteSpace(jobRef))      throw new InvalidOperationException(Reason("job-ref-empty"));
        if (sampleIndex < 0)                        throw new InvalidOperationException(Reason("sample-index-negative"));
        if (string.IsNullOrWhiteSpace(targetRef))   throw new InvalidOperationException(Reason("target-ref-empty"));
        if (actualTargetWidth  <= 0)                throw new InvalidOperationException(Reason("actual-target-width-non-positive"));
        if (actualTargetHeight <= 0)                throw new InvalidOperationException(Reason("actual-target-height-non-positive"));
        return new BuUpscaleOutcome(
            Schema:             BuUpscaleOutcome.SchemaTag,
            JobRef:             jobRef,
            SampleIndex:        sampleIndex,
            TargetRef:          targetRef,
            ActualTargetWidth:  actualTargetWidth,
            ActualTargetHeight: actualTargetHeight,
            OutcomeHashBlake2b: "",
            SignatureHex:       "");
    }

    private static byte[] CanonicalJson(BuUpscaleOutcome o)
    {
        var stripped = o with { OutcomeHashBlake2b = "", SignatureHex = "" };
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

    public static BuUpscaleOutcome Sign(BuUpscaleOutcome o, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(o);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return o with
        {
            OutcomeHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BuUpscaleOutcome o, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(o);
        if (string.IsNullOrEmpty(o.OutcomeHashBlake2b)) return false;
        if (string.IsNullOrEmpty(o.SignatureHex))       return false;
        var bytes = CanonicalJson(o);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), o.OutcomeHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + o.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

// Bharat Cinema OS · N16 sub-step N16.3 · CclAxisObservation + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public sealed record CclAxisObservation(
    string Schema,
    string CompositionRef,
    int    SampleIndex,
    string Axis,
    int    ObservedValueBp,
    string ObsHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ccl.observation.v1";
}

public static class CclAxisObservationSigner
{
    public const string Ns = "cinema.ccl.observation";

    public static CclAxisObservation Assemble(
        string compositionRef,
        int    sampleIndex,
        string axis,
        int    observedValueBp)
    {
        if (string.IsNullOrWhiteSpace(compositionRef))         throw new InvalidOperationException(Reason("composition-ref-empty"));
        if (sampleIndex < 0)                                   throw new InvalidOperationException(Reason("sample-index-negative"));
        if (!CclVerificationAxes.IsAxis(axis))                 throw new InvalidOperationException(Reason("axis-not-in-catalogue"));
        if (observedValueBp < 0 || observedValueBp > 10000)    throw new InvalidOperationException(Reason("observed-value-out-of-range"));
        return new CclAxisObservation(
            Schema:          CclAxisObservation.SchemaTag,
            CompositionRef:  compositionRef,
            SampleIndex:     sampleIndex,
            Axis:            axis,
            ObservedValueBp: observedValueBp,
            ObsHashBlake2b:  "",
            SignatureHex:    "");
    }

    private static byte[] CanonicalJson(CclAxisObservation o)
    {
        var stripped = o with { ObsHashBlake2b = "", SignatureHex = "" };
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

    public static CclAxisObservation Sign(CclAxisObservation o, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(o);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return o with
        {
            ObsHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex   = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CclAxisObservation o, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(o);
        if (string.IsNullOrEmpty(o.ObsHashBlake2b)) return false;
        if (string.IsNullOrEmpty(o.SignatureHex))   return false;
        var bytes = CanonicalJson(o);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), o.ObsHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + o.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

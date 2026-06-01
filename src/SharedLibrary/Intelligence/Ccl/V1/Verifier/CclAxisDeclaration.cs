// Bharat Cinema OS · N16 sub-step N16.2 · CclAxisDeclaration + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ccl.V1.Verifier;

public sealed record CclAxisDeclaration(
    string Schema,
    string CompositionRef,
    int    SampleIndex,
    string Axis,
    int    ExpectedValueBp,
    int    ToleranceBp,
    string DeclHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ccl.declaration.v1";
}

public static class CclAxisDeclarationSigner
{
    public const string Ns = "cinema.ccl.declaration";

    public static CclAxisDeclaration Assemble(
        string compositionRef,
        int    sampleIndex,
        string axis,
        int    expectedValueBp,
        int    toleranceBp)
    {
        if (string.IsNullOrWhiteSpace(compositionRef))                throw new InvalidOperationException(Reason("composition-ref-empty"));
        if (sampleIndex < 0)                                          throw new InvalidOperationException(Reason("sample-index-negative"));
        if (!CclVerificationAxes.IsAxis(axis))                        throw new InvalidOperationException(Reason("axis-not-in-catalogue"));
        if (expectedValueBp < 0 || expectedValueBp > 10000)           throw new InvalidOperationException(Reason("expected-value-out-of-range"));
        if (toleranceBp < 0 || toleranceBp > 10000)                   throw new InvalidOperationException(Reason("tolerance-out-of-range"));
        return new CclAxisDeclaration(
            Schema:          CclAxisDeclaration.SchemaTag,
            CompositionRef:  compositionRef,
            SampleIndex:     sampleIndex,
            Axis:            axis,
            ExpectedValueBp: expectedValueBp,
            ToleranceBp:     toleranceBp,
            DeclHashBlake2b: "",
            SignatureHex:    "");
    }

    private static byte[] CanonicalJson(CclAxisDeclaration d)
    {
        var stripped = d with { DeclHashBlake2b = "", SignatureHex = "" };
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

    public static CclAxisDeclaration Sign(CclAxisDeclaration d, BigInteger dPriv, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(d);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, dPriv, n);
        return d with
        {
            DeclHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CclAxisDeclaration d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(d);
        if (string.IsNullOrEmpty(d.DeclHashBlake2b)) return false;
        if (string.IsNullOrEmpty(d.SignatureHex))    return false;
        var bytes = CanonicalJson(d);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), d.DeclHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + d.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

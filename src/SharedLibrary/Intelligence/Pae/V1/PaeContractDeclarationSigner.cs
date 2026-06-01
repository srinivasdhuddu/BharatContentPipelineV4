// Bharat Cinema OS - PAE - PaeContractDeclarationSigner.
// Canonical JSON -> Blake2b-256 -> textbook RSA, charter fixture
// triple. Mirrors AssetManifestSigner.
// Reason-trace Ns = "rcos.contract.declaration".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1;

public static class PaeContractDeclarationSigner
{
    public const string Ns = "rcos.contract.declaration";

    public static PaeContractDeclaration Assemble(
        string jobId,
        string role,
        string expectedRequestHashBlake2b,
        string envReactGuardHashBlake2b,
        string cameraIntentPlanHashBlake2b,
        string bgmAdaptiveReceiptHashBlake2b,
        string vfxContextualReceiptHashBlake2b,
        string utcIso)
    {
        if (string.IsNullOrWhiteSpace(jobId))   throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(role))    throw new InvalidOperationException(Reason("role-empty"));
        if (string.IsNullOrWhiteSpace(expectedRequestHashBlake2b)) throw new InvalidOperationException(Reason("expected-request-hash-empty"));
        if (string.IsNullOrWhiteSpace(utcIso))  throw new InvalidOperationException(Reason("utc-empty"));
        return new PaeContractDeclaration(
            JobId: jobId,
            Role: role,
            ExpectedRequestHashBlake2b: expectedRequestHashBlake2b,
            EnvReactGuardHashBlake2b: envReactGuardHashBlake2b ?? "",
            CameraIntentPlanHashBlake2b: cameraIntentPlanHashBlake2b ?? "",
            BgmAdaptiveReceiptHashBlake2b: bgmAdaptiveReceiptHashBlake2b ?? "",
            VfxContextualReceiptHashBlake2b: vfxContextualReceiptHashBlake2b ?? "",
            UtcIso: utcIso,
            DeclarationHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(PaeContractDeclaration d)
    {
        var stripped = d with { DeclarationHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static PaeContractDeclaration Sign(PaeContractDeclaration d, BigInteger dKey, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(d);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, dKey, n);
        return d with
        {
            DeclarationHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PaeContractDeclaration d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(d);
        if (string.IsNullOrEmpty(d.DeclarationHashBlake2b)) return false;
        if (string.IsNullOrEmpty(d.SignatureHex)) return false;
        var bytes = CanonicalJson(d);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), d.DeclarationHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + d.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

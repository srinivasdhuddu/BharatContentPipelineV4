// P1.15 — Signed receipt that pins the final image-hygiene policy.
// Mirrors LegalConsentManifestReceiptSigner / KrishnaIdentityManifest
// ReceiptSigner: canonical JSON + Blake2b-256 + textbook RSA.
// Reason-trace Ns: cinema.prelaunch.image-hygiene.
// Schema tag: cinema.image-hygiene.attestation.v1.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>
/// P1.15 — Signed pin of the image-hygiene attestation surface.
/// Patterns are sorted Ordinal by
/// <see cref="ImageHygienePatternEntry.Glob"/> in canonical JSON so
/// reorder still verifies after re-sign.
/// </summary>
public sealed record ImageHygieneAttestationReceipt(
    string Schema,
    int    PatternCount,
    IReadOnlyList<ImageHygienePatternEntry> Patterns,
    string PublishedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.image-hygiene.attestation.v1";
}

/// <summary>P1.15 — one forbidden-pattern row in the signed receipt.</summary>
public sealed record ImageHygienePatternEntry(
    string Section,
    string Glob,
    string Reason);

/// <summary>
/// P1.15 — Pure-static signer. Mirrors
/// <see cref="LegalConsentManifestReceiptSigner"/> exactly.
/// </summary>
public static class ImageHygieneAttestationReceiptSigner
{
    public const string Ns = "cinema.prelaunch.image-hygiene";

    public static byte[] CanonicalJson(ImageHygieneAttestationReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
            Patterns           = receipt.Patterns?
                .OrderBy(p => p.Glob, StringComparer.Ordinal)
                .ToArray() ?? Array.Empty<ImageHygienePatternEntry>(),
        };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy  = JsonNamingPolicy.CamelCase,
            NumberHandling       = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms,
            new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static ImageHygieneAttestationReceipt Sign(
        ImageHygieneAttestationReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes   = CanonicalJson(receipt);
        var    hash    = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg    = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig    = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(ImageHygieneAttestationReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))       return false;

        byte[] bytes   = CanonicalJson(receipt);
        var    hash    = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig         = BigInteger.Parse("0" + receipt.SignatureHex,
                                            NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered   = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }
}

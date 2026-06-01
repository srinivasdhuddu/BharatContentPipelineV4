// P1.14 — Signed receipt that pins the legal / consent / license
// clearance matrix. Mirrors GpuHostManifestReceiptSigner: canonical
// JSON + Blake2b-256 + textbook RSA. Reason-trace Ns:
// cinema.prelaunch.legal.
// Schema tag: cinema.legal.consent.manifest.v1.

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
/// P1.14 — Signed pin of the legal / consent clearance surface. Rows
/// are sorted Ordinal by <see cref="LegalClearanceEntry.AssetCategory"/>
/// in canonical JSON so reorder still verifies after re-sign.
/// </summary>
public sealed record LegalConsentManifestReceipt(
    string Schema,
    int    RowCount,
    IReadOnlyList<LegalClearanceEntry> Rows,
    string PublishedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.legal.consent.manifest.v1";
}

/// <summary>P1.14 — one clearance row in the signed receipt.</summary>
public sealed record LegalClearanceEntry(
    string AssetCategory,
    string ClearanceType,
    string LicenseTag,
    string Source,
    string CarryOverFromPhase);

/// <summary>
/// P1.14 — Pure-static signer. Mirrors the canonical JSON + Blake2b-256
/// + textbook RSA receipt-signer pattern used across SharedLibrary.Receipts.
/// </summary>
public static class LegalConsentManifestReceiptSigner
{
    public const string Ns = "cinema.prelaunch.legal";

    public static byte[] CanonicalJson(LegalConsentManifestReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
            Rows               = receipt.Rows?
                .OrderBy(r => r.AssetCategory, StringComparer.Ordinal)
                .ToArray() ?? Array.Empty<LegalClearanceEntry>(),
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

    public static LegalConsentManifestReceipt Sign(
        LegalConsentManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(LegalConsentManifestReceipt receipt, BigInteger eExp, BigInteger n)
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

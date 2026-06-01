// P2.9 — Signed receipt attesting that the per-story legal publish-gate
// decision honours the deterministic contract pinned by
// `LegalPublishGateMatrix`. Mirrors
// `StoryOutputBundleManifestReceiptSigner` exactly: canonical JSON +
// Blake2b-256 + textbook RSA.
// Reason-trace Ns: cinema.phase2.legal-gate.
// Schema tag:    cinema.legal-publish-gate.manifest.v1.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>P2.9 — Signed per-story legal publish-gate manifest.</summary>
public sealed record LegalPublishGateManifestReceipt(
    string Schema,
    string StoryId,
    string Tier,
    string BundleContractHashHex,
    string LegalManifestHashHex,
    string RequiredCategoriesCsv,
    string RequiredCategoriesHashHex,
    string GateDecision,
    bool   PublishAllowed,
    string GeneratedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.legal-publish-gate.manifest.v1";
}

/// <summary>
/// P2.9 — Pure-static signer. Mirrors
/// <see cref="StoryOutputBundleManifestReceiptSigner"/> exactly.
/// </summary>
public static class LegalPublishGateManifestReceiptSigner
{
    public const string Ns = "cinema.phase2.legal-gate";

    public static byte[] CanonicalJson(LegalPublishGateManifestReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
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

    public static LegalPublishGateManifestReceipt Sign(
        LegalPublishGateManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes   = CanonicalJson(receipt);
        var    hash    = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with
        {
            ContentHashBlake2b = hashHex,
            SignatureHex       = sigHex,
        };
    }

    public static bool Verify(
        LegalPublishGateManifestReceipt receipt, BigInteger eExp, BigInteger n)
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

    /// <summary>First 16 hex chars (64 bits) of Blake2b-256 over UTF-8.</summary>
    public static string HashHex16(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var bytes = Encoding.UTF8.GetBytes(content);
        var hash  = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest)[..16];
    }
}

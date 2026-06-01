// P1.10 — Signed attestation that a real motif audio library manifest
// was published. Mirrors BackupAttestationReceiptSigner exactly:
// canonical JSON + Blake2b-256 + textbook RSA, MotifAssetEntries
// sorted by MotifId Ordinal so semantically equal manifests hash
// identically regardless of authoring order.
// Reason-trace Ns: cinema.prelaunch.motif-library.
// Schema tag: cinema.bgm.motif-manifest.v1.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.MotifAssets;

namespace SharedLibrary.Receipts;

/// <summary>
/// P1.10 — Signed receipt produced when a real motif audio library
/// is published. The receipt's <see cref="ManifestHashBlake2b"/>
/// pins the canonical-JSON hash of the
/// <see cref="MotifAssetManifest"/>; the signature pins the receipt
/// to the charter signing-key triple.
/// </summary>
public sealed record MotifAssetManifestReceipt(
    string Schema,
    string ManifestVersion,
    int    EntryCount,
    string ManifestHashBlake2b,
    string PublishedAtUtcIso,
    string OperatorId,
    IReadOnlyList<string> MotifIds,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bgm.motif-manifest.v1";
}

/// <summary>
/// P1.10 — Pure-static signer for
/// <see cref="MotifAssetManifestReceipt"/>. Mirrors
/// <see cref="BackupAttestationReceiptSigner"/>.
/// </summary>
public static class MotifAssetManifestReceiptSigner
{
    public const string Ns = "cinema.prelaunch.motif-library";

    public static byte[] CanonicalJson(MotifAssetManifestReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
            MotifIds           = receipt.MotifIds?.OrderBy(m => m, StringComparer.Ordinal).ToArray()
                                  ?? Array.Empty<string>(),
        };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy  = JsonNamingPolicy.CamelCase,
            NumberHandling       = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static MotifAssetManifestReceipt Sign(
        MotifAssetManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes = CanonicalJson(receipt);
        var    hash  = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(MotifAssetManifestReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))       return false;

        byte[] bytes = CanonicalJson(receipt);
        var    hash  = Blake2bHash.Hash(bytes, 32);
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

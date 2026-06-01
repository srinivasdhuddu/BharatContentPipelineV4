// P2.5 — Signed receipt attesting that the per-shot motif binding
// for one Bharat Five-Tier story honours the deterministic
// contract pinned by StoryMotifBindingMatrix. Mirrors
// VoiceTrackManifestReceiptSigner exactly: canonical JSON +
// Blake2b-256 + textbook RSA.
// Reason-trace Ns: cinema.phase2.motif-binding.
// Schema tag:    cinema.motif-binding.manifest.v1.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>P2.5 — Signed per-output motif-binding manifest.</summary>
public sealed record MotifBindingManifestReceipt(
    string Schema,
    string StoryId,
    string Tier,
    string Genre,
    string BaseMotifId,
    int    ShotCount,
    string PerShotMotifIdsCanonicalCsv,
    string DistinctMotifIdsCanonicalCsv,
    string GeneratedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.motif-binding.manifest.v1";
}

/// <summary>
/// P2.5 — Pure-static signer. Mirrors
/// <see cref="VoiceTrackManifestReceiptSigner"/> exactly.
/// </summary>
public static class MotifBindingManifestReceiptSigner
{
    public const string Ns = "cinema.phase2.motif-binding";

    public static byte[] CanonicalJson(MotifBindingManifestReceipt receipt)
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

    public static MotifBindingManifestReceipt Sign(
        MotifBindingManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes   = CanonicalJson(receipt);
        var    hash    = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(MotifBindingManifestReceipt receipt, BigInteger eExp, BigInteger n)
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

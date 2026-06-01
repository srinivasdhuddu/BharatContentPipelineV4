// P2.11 — Signed receipt attesting the all-13 first-output
// orchestration aggregate honours the deterministic contract pinned
// by `AllStoriesFirstOutputMatrix`. Mirrors
// `T01FirstOutputManifestReceiptSigner` exactly: canonical JSON +
// Blake2b-256 + textbook RSA (manual Verify pattern).
// Reason-trace Ns: cinema.phase2.all-stories-first-output.
// Schema tag:    cinema.all-stories-first-output.manifest.v1.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>P2.11 — Signed all-13 first-output aggregate manifest.</summary>
public sealed record AllStoriesFirstOutputManifestReceipt(
    string Schema,
    int    StoryCount,
    string PerStoryHashesCanonical,
    string AggregateOrchestrationHashHex,
    int    TotalShots,
    int    TotalFrames,
    double TotalDurationSec,
    bool   AllGatesAllowPublish,
    string GeneratedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.all-stories-first-output.manifest.v1";
}

/// <summary>P2.11 — Pure-static signer.</summary>
public static class AllStoriesFirstOutputManifestReceiptSigner
{
    public const string Ns = "cinema.phase2.all-stories-first-output";

    public static byte[] CanonicalJson(AllStoriesFirstOutputManifestReceipt receipt)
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

    public static AllStoriesFirstOutputManifestReceipt Sign(
        AllStoriesFirstOutputManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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
        AllStoriesFirstOutputManifestReceipt receipt, BigInteger eExp, BigInteger n)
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

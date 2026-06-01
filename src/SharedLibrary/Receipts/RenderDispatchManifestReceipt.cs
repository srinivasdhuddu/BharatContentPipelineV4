// P2.7 — Signed receipt attesting that the per-story Blender render
// dispatch plan honours the deterministic contract pinned by
// `BlenderShotDispatchMatrix`. Canonical JSON +
// Blake2b-256 + textbook RSA.
// Reason-trace Ns: cinema.phase2.render-dispatch.
// Schema tag:    cinema.render-dispatch.manifest.v1.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>P2.7 — Signed per-story render-dispatch manifest.</summary>
public sealed record RenderDispatchManifestReceipt(
    string Schema,
    string StoryId,
    string Tier,
    int    Fps,
    int    Width,
    int    Height,
    int    ShotCount,
    int    PerShotFrameCount,
    int    TotalFrames,
    double TotalDurationSec,
    string PerShotSeedsCanonicalCsv,
    string PerShotArgvHashesCanonicalCsv,
    string PerShotOutputPathsCanonicalCsv,
    string DistinctActorIdsCanonicalCsv,
    string DistinctPoseTagsCanonicalCsv,
    string DistinctMotifIdsCanonicalCsv,
    string DistinctCameraMovesCanonicalCsv,
    string GeneratedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.render-dispatch.manifest.v1";
}

/// <summary>
/// P2.7 — Pure-static signer. Canonical JSON + Blake2b-256 + textbook RSA
/// receipt-signer pattern shared with the rest of SharedLibrary.Receipts.
/// </summary>
public static class RenderDispatchManifestReceiptSigner
{
    public const string Ns = "cinema.phase2.render-dispatch";

    public static byte[] CanonicalJson(RenderDispatchManifestReceipt receipt)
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

    public static RenderDispatchManifestReceipt Sign(
        RenderDispatchManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(RenderDispatchManifestReceipt receipt, BigInteger eExp, BigInteger n)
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

    /// <summary>
    /// Convenience helper: hash one argv-canonical string to a stable
    /// 16-hex-char prefix using Blake2b-256. Used by the manifest to
    /// pin argv integrity per shot without exploding the receipt size.
    /// </summary>
    public static string ArgvHashHex(string argvCanonical)
    {
        ArgumentNullException.ThrowIfNull(argvCanonical);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(argvCanonical);
        var    hash  = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest)[..16];
    }
}

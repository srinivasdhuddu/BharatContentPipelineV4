// P2.12 — Signed Phase-2 acceptance receipt. Mirrors
// `AllStoriesFirstOutputManifestReceiptSigner` exactly: canonical
// JSON + Blake2b-256 + textbook RSA (manual Verify pattern).
// Reason-trace Ns: cinema.phase2.acceptance.
// Schema tag:    cinema.phase-2.acceptance.v1.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>P2.12 — Signed Phase-2 acceptance manifest.</summary>
public sealed record Phase2AcceptanceManifestReceipt(
    string Schema,
    int    SubPhaseCount,
    string SubPhaseRowsCanonical,
    string P11AggregateHashHex,
    int    ExpectedTotalShots,
    int    ExpectedTotalFrames,
    double ExpectedTotalDurationSec,
    bool   AllSubPhasesAccepted,
    string AcceptanceHashHex,
    string ParentTrigger,
    string GeneratedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.phase-2.acceptance.v1";
}

/// <summary>P2.12 — Pure-static signer.</summary>
public static class Phase2AcceptanceManifestReceiptSigner
{
    public const string Ns = "cinema.phase2.acceptance";

    public static byte[] CanonicalJson(Phase2AcceptanceManifestReceipt receipt)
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

    public static Phase2AcceptanceManifestReceipt Sign(
        Phase2AcceptanceManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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
        Phase2AcceptanceManifestReceipt receipt, BigInteger eExp, BigInteger n)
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

    public static string HashHex16(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var bytes = Encoding.UTF8.GetBytes(content);
        var hash  = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest)[..16];
    }
}

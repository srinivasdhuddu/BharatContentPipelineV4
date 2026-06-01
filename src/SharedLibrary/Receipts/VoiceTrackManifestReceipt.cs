// P2.4 — Signed receipt attesting that one Bharat Five-Tier story's
// Telugu (N1) voice track honours the per-beat budget contract
// pinned by TeluguVoiceBeatBudgetMatrix. Mirrors
// ScriptManifestReceiptSigner exactly: canonical JSON + Blake2b-256
// + textbook RSA.
// Reason-trace Ns: cinema.phase2.telugu-voice.
// Schema tag:    cinema.voice-track.manifest.v1.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Receipts;

/// <summary>P2.4 — Signed per-output Telugu voice-track manifest.</summary>
public sealed record VoiceTrackManifestReceipt(
    string Schema,
    string StoryId,
    string Tier,
    string Language,
    int    BeatCount,
    double PerBeatTargetSec,
    double PerBeatToleranceSec,
    double TotalTargetSec,
    double TotalActualSec,
    string PerBeatObservedCanonicalCsv,
    string PerBeatPlanCanonicalCsv,
    string FinalMp3HashBlake2b,
    string GeneratedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.voice-track.manifest.v1";
}

/// <summary>
/// P2.4 — Pure-static signer. Mirrors
/// <see cref="ScriptManifestReceiptSigner"/> exactly.
/// </summary>
public static class VoiceTrackManifestReceiptSigner
{
    public const string Ns = "cinema.phase2.telugu-voice";

    public static byte[] CanonicalJson(VoiceTrackManifestReceipt receipt)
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

    public static VoiceTrackManifestReceipt Sign(
        VoiceTrackManifestReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(VoiceTrackManifestReceipt receipt, BigInteger eExp, BigInteger n)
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

// P1.11 — Signed receipt that pins the TTS coverage matrix for the
// canonical 11-language pipeline. Mirrors MotifAssetManifestReceiptSigner
// and BackupAttestationReceiptSigner exactly: canonical JSON +
// Blake2b-256 + textbook RSA. Reason-trace Ns: cinema.prelaunch.tts.
// Schema tag: cinema.tts.coverage.v1.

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
/// P1.11 — Signed pin of TTS provider coverage for the 11-language
/// pipeline. Lists every <c>Language</c> enum value + (Sarvam speaker,
/// Sarvam code, IndicTts code, availability flags). Sorted Ordinal by
/// <see cref="TtsLanguageEntry.LanguageName"/> so semantically equal
/// coverage hashes identically regardless of row order.
/// </summary>
public sealed record TtsCoverageReceipt(
    string Schema,
    int    LanguageCount,
    IReadOnlyList<TtsLanguageEntry> Languages,
    string PublishedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.tts.coverage.v1";
}

/// <summary>P1.11 — one row of the signed coverage receipt.</summary>
public sealed record TtsLanguageEntry(
    string LanguageName,
    string Iso639_1,
    string SarvamSpeakerId,
    string SarvamLanguageCode,
    string IndicTtsLanguageCode,
    bool   SarvamAvailable,
    bool   IndicTtsAvailable);

/// <summary>
/// P1.11 — Pure-static signer for <see cref="TtsCoverageReceipt"/>.
/// Mirrors <see cref="MotifAssetManifestReceiptSigner"/>.
/// </summary>
public static class TtsCoverageReceiptSigner
{
    public const string Ns = "cinema.prelaunch.tts";

    public static byte[] CanonicalJson(TtsCoverageReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
            Languages          = receipt.Languages?
                .OrderBy(e => e.LanguageName, StringComparer.Ordinal)
                .ToArray() ?? Array.Empty<TtsLanguageEntry>(),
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

    public static TtsCoverageReceipt Sign(
        TtsCoverageReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TtsCoverageReceipt receipt, BigInteger eExp, BigInteger n)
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

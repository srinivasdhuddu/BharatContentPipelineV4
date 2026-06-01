// P1.8 — Signed provenance receipt emitted by the content-moderation
// gate when content is BLOCKED before storage write / upload. Mirrors
// the established RecipeSigner / StageOutcomeReceiptSigner pattern
// (canonical-JSON + Blake2b-256 + textbook RSA, charter rule #9).
// Reason-trace Ns: cinema.prelaunch.moderation.
// Schema tag: cinema.moderation.reject.v1.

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
/// P1.8 — Signed receipt produced when the
/// <see cref="SharedLibrary.Moderation.IContentModerationGate"/>
/// blocks content. Stored alongside the review result so the block is
/// replayable and tamper-evident.
/// </summary>
public sealed record ModerationRejectReceipt(
    string Schema,
    string JobId,
    string LanguageJobId,
    string Language,
    string Reason,
    IReadOnlyList<string> MatchedPatterns,
    string EvaluatedAtUtcIso,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.moderation.reject.v1";
}

/// <summary>
/// P1.8 — Pure-static signer for <see cref="ModerationRejectReceipt"/>.
/// Mirrors <see cref="StageOutcomeReceiptSigner"/> exactly so existing
/// verifier toolchains work unchanged.
/// </summary>
public static class ModerationRejectReceiptSigner
{
    public const string Ns = "cinema.prelaunch.moderation";

    public static byte[] CanonicalJson(ModerationRejectReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with
        {
            ContentHashBlake2b = "",
            SignatureHex       = "",
            // pin pattern order so the canonical form is stable
            MatchedPatterns    = receipt.MatchedPatterns?.OrderBy(p => p, StringComparer.Ordinal).ToArray()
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

    public static ModerationRejectReceipt Sign(
        ModerationRejectReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(ModerationRejectReceipt receipt, BigInteger eExp, BigInteger n)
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

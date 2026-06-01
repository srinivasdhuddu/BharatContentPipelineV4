// P2.1 — Signed receipt attesting that a rendered output honours the
// per-story render-duration contract pinned by TierRenderBudgetMatrix.
// Mirrors LegalConsentManifestReceiptSigner / ImageHygieneAttestation
// ReceiptSigner: canonical JSON + Blake2b-256 + textbook RSA.
// Reason-trace Ns: cinema.phase2.render-budget.
// Schema tag:    cinema.render-budget.attestation.v1.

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

/// <summary>P2.1 — Signed per-output render-budget attestation.</summary>
public sealed record TierRenderBudgetAttestationReceipt(
    string Schema,
    string StoryId,
    string Tier,
    double TargetDurationSec,
    double ToleranceSec,
    double ActualDurationSec,
    bool   WithinBudget,
    string PublishedAtUtcIso,
    string OperatorId,
    string ContentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.render-budget.attestation.v1";
}

/// <summary>
/// P2.1 — Pure-static signer. Mirrors
/// <see cref="ImageHygieneAttestationReceiptSigner"/> exactly.
/// </summary>
public static class TierRenderBudgetAttestationReceiptSigner
{
    public const string Ns = "cinema.phase2.render-budget";

    public static byte[] CanonicalJson(TierRenderBudgetAttestationReceipt receipt)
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

    public static TierRenderBudgetAttestationReceipt Sign(
        TierRenderBudgetAttestationReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierRenderBudgetAttestationReceipt receipt, BigInteger eExp, BigInteger n)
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

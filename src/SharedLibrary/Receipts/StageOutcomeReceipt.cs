using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Receipts;

/// <summary>
/// RCOS-L1 — Per-stage outcome receipt (Ns <c>cinema.rcos.receipts.stage</c>).
/// Emitted by <c>PipelineOrchestratorCore</c> after every stage executor
/// returns. Carries enough information to replay (JobId, Stage, Language,
/// Status, AttemptNumber) and is signed with the charter triple
/// (D=2753, E=17, N=3233 for fixtures) mirroring
/// <see cref="RecipeSigner"/>'s canonical-JSON + Blake2b-256 + textbook RSA path.
/// Schema: <c>cinema.rcos.receipts.stage.v1</c>.
/// </summary>
public sealed record StageOutcomeReceipt(
    string Schema,
    string JobId,
    string LanguageJobId,
    string Stage,
    string LanguageCode,
    int AttemptNumber,
    bool Success,
    string ResultStatus,
    string? ErrorCode,
    string ExecutedAtUtcIso,
    long DurationMs,
    string ContentHashBlake2b,
    string SignatureHex);

/// <summary>
/// RCOS-L1 — Signer for <see cref="StageOutcomeReceipt"/>. Pure-static,
/// mirrors <see cref="RecipeSigner"/> exactly so existing verifier
/// toolchains work.
/// </summary>
public static class StageOutcomeReceiptSigner
{
    private const string Ns = "cinema.rcos.receipts.stage.sign";
    public const string Schema = "cinema.rcos.receipts.stage.v1";

    public static byte[] CanonicalJson(StageOutcomeReceipt receipt)
    {
        var stripped = receipt with { ContentHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new System.Text.Json.Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static StageOutcomeReceipt Sign(StageOutcomeReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        if (receipt is null) throw new ArgumentNullException(nameof(receipt), Ns + ":receipt-null");
        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(StageOutcomeReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }
}

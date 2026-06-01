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
/// RCOS-INFRA-3 — Honest-failure receipt for asset providers.
///
/// <para>
/// Emitted by <c>AssetFactoryService</c> whenever a configured external
/// provider (ComfyUI, GPTImage, Pixabay, Sarvam, …) is unavailable or
/// not configured for the requested category. The receipt is signed
/// and persisted via the L1 <see cref="IReceiptBus"/>, then the job
/// fails — NEVER a fake success.
/// </para>
///
/// <para>
/// Schema: <c>cinema.asset.provider.unavailable.v1</c>.
/// </para>
/// </summary>
public sealed record AssetProviderUnavailableReceipt(
    string Schema,
    string JobId,
    string Category,
    string ProviderId,
    string Reason,
    string DetailMessage,
    string FailedAtUtcIso,
    string ContentHashBlake2b,
    string SignatureHex);

/// <summary>
/// RCOS-INFRA-3 — Signer for <see cref="AssetProviderUnavailableReceipt"/>.
/// Pure-static; mirrors <see cref="RecipeSigner"/> exactly so the existing
/// verifier toolchain (canonical-JSON → Blake2b-256 → textbook RSA via the
/// charter fixture triple D=2753, E=17, N=3233) applies unchanged.
/// </summary>
public static class AssetProviderUnavailableReceiptSigner
{
    private const string Ns = "cinema.asset.provider.unavailable.sign";
    public const string Schema = "cinema.asset.provider.unavailable.v1";

    public static byte[] CanonicalJson(AssetProviderUnavailableReceipt receipt)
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
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static AssetProviderUnavailableReceipt Sign(
        AssetProviderUnavailableReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(AssetProviderUnavailableReceipt receipt, BigInteger eExp, BigInteger n)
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

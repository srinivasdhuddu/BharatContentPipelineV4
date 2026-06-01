// Bharat Cinema OS Â· E1.T1 â€” Tier A frame receipt signer.
//
// Assemble refuses any unsigned request (charter Â§9). Mirrors
// AssetLedgerSigner / MusicCompositionReceiptSigner patterns.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Frame;

public static class TierAFrameReceiptSigner
{
    public const string Ns = "cinema.tier.a.real.frame.receipt.sign";

    /// <summary>
    /// Build an unsigned receipt from a signed request + rendered
    /// frame bytes. Refuses unsigned request with a Ns-stamped
    /// reason. Frame bytes are hashed via Blake2b-256.
    /// </summary>
    public static TierAFrameReceipt Assemble(
        TierAFrameRequest signedRequest,
        byte[] frameBytes,
        string mimeType,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(frameBytes);
        ArgumentNullException.ThrowIfNull(mimeType);

        if (!TierAFrameRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unsigned"));

        var bytesHash = Blake2bHash.Hash(frameBytes, 32);
        string bytesHashHex = Convert.ToHexString(bytesHash.Digest);

        return new TierAFrameReceipt(
            Schema: TierAFrameReceipt.SchemaTag,
            RequestHashBlake2b: signedRequest.RequestHashBlake2b,
            FrameBytesHashBlake2b: bytesHashHex,
            WidthPx: signedRequest.WidthPx,
            HeightPx: signedRequest.HeightPx,
            MimeType: mimeType,
            ModelTag: signedRequest.ModelTag,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TierAFrameReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static TierAFrameReceipt Sign(TierAFrameReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ReceiptHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(TierAFrameReceipt receipt, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

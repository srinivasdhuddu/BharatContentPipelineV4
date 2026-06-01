// Bharat Cinema OS · E5.H1 — Tier-E frame receipt signer.
//
// Pure-static. Assemble refuses unsigned upstream scene request
// and out-of-range frame index. Mirrors TierCFrameReceiptSigner.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Scene;

public static class TierEFrameReceiptSigner
{
    public const string Ns = "cinema.tier.e.real.frame.receipt.sign";

    public static TierEFrameReceipt Assemble(
        TierESceneRequest signedRequest,
        int frameIndex,
        byte[] frameBytes,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(frameBytes);
        if (!TierESceneRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (frameIndex < 0 || frameIndex >= signedRequest.FrameCount)
            throw new InvalidOperationException(Reason("frame-index-out-of-range"));

        var bytesHash = Blake2bHash.Hash(frameBytes, 32);
        string bytesHashHex = Convert.ToHexString(bytesHash.Digest);

        return new TierEFrameReceipt(
            Schema: TierEFrameReceipt.SchemaTag,
            RequestHashBlake2b: signedRequest.RequestHashBlake2b,
            FrameIndex: frameIndex,
            FrameBytesHashBlake2b: bytesHashHex,
            WidthPx: signedRequest.WidthPx,
            HeightPx: signedRequest.HeightPx,
            MimeType: "image/png",
            RendererTag: signedRequest.RendererTag,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TierEFrameReceipt receipt)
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

    public static TierEFrameReceipt Sign(TierEFrameReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);
        return receipt with { ReceiptHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(TierEFrameReceipt receipt, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;
        var bytes = CanonicalJson(receipt);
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

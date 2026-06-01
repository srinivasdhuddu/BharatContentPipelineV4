// Bharat Cinema OS Â· E3.C1 â€” Tier C frame receipt signer.
//
// Pure-static. Assemble refuses unsigned upstream scene request.
// Mirrors TierBDepthReceiptSigner. Charter triple.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.C.V1.Scene;

public static class TierCFrameReceiptSigner
{
    public const string Ns = "cinema.tier.c.real.frame.receipt.sign";

    public static TierCFrameReceipt Assemble(
        TierCSceneRequest signedRequest,
        int frameIndex,
        byte[] frameBytes,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(frameBytes);
        if (!TierCSceneRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (frameIndex < 0 || frameIndex >= signedRequest.FrameCount)
            throw new InvalidOperationException(Reason("frame-index-out-of-range"));

        var bytesHash = Blake2bHash.Hash(frameBytes, 32);
        string bytesHashHex = Convert.ToHexString(bytesHash.Digest);

        return new TierCFrameReceipt(
            Schema: TierCFrameReceipt.SchemaTag,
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

    public static byte[] CanonicalJson(TierCFrameReceipt receipt)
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

    public static TierCFrameReceipt Sign(TierCFrameReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierCFrameReceipt receipt, BigInteger eExp, BigInteger n)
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

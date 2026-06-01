// Bharat Cinema OS Â· E2.B5 â€” Tier B shot receipt signer.
//
// Pure-static. Chains signed depth + signed multi-plane camera +
// signed voice + signed music composition into a Tier B shot
// receipt. Refuses every unsigned upstream and depthâ†”camera chain
// mismatch with Ns-stamped reasons.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Music.V1.Receipt;
using SharedLibrary.Intelligence.Tiers.A.V1.Voice;
using SharedLibrary.Intelligence.Tiers.B.V1.Camera;
using SharedLibrary.Intelligence.Tiers.B.V1.Depth;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.B.V1.Shot;

public static class TierBShotReceiptSigner
{
    public const string Ns = "cinema.tier.b.real.shot.sign";

    public static TierBShotReceipt Assemble(
        string shotId,
        TierBDepthReceipt signedDepth,
        TierBMultiPlaneCameraReceipt signedCamera,
        TierAVoiceReceipt signedVoice,
        MusicCompositionReceipt signedMusic,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(shotId);
        ArgumentNullException.ThrowIfNull(signedDepth);
        ArgumentNullException.ThrowIfNull(signedCamera);
        ArgumentNullException.ThrowIfNull(signedVoice);
        ArgumentNullException.ThrowIfNull(signedMusic);

        if (!TierBDepthReceiptSigner.Verify(signedDepth, eExp, n))
            throw new InvalidOperationException(Reason("depth-unsigned"));
        if (!TierBMultiPlaneCameraReceiptSigner.Verify(signedCamera, eExp, n))
            throw new InvalidOperationException(Reason("camera-unsigned"));
        if (!TierAVoiceReceiptSigner.Verify(signedVoice, eExp, n))
            throw new InvalidOperationException(Reason("voice-unsigned"));
        if (!MusicCompositionReceiptSigner.Verify(signedMusic, eExp, n))
            throw new InvalidOperationException(Reason("music-unsigned"));

        if (!string.Equals(signedCamera.DepthReceiptHashBlake2b, signedDepth.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("depth-camera-mismatch"));

        return new TierBShotReceipt(
            Schema: TierBShotReceipt.SchemaTag,
            ShotId: shotId,
            DepthReceiptHashBlake2b: signedDepth.ReceiptHashBlake2b,
            CameraReceiptHashBlake2b: signedCamera.ReceiptHashBlake2b,
            VoiceReceiptHashBlake2b: signedVoice.ReceiptHashBlake2b,
            MusicCompositionReceiptHashBlake2b: signedMusic.ReceiptHashBlake2b,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TierBShotReceipt receipt)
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

    public static TierBShotReceipt Sign(TierBShotReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierBShotReceipt receipt, BigInteger eExp, BigInteger n)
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

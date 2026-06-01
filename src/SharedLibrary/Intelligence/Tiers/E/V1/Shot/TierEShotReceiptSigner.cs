// Bharat Cinema OS Â· E5.H5 â€” Tier-E shot receipt signer.
//
// Pure-static. Chains signed Tier-E scene request, signed rig
// receipt, ordered signed per-frame receipts (merkle-rolled),
// signed Tier A voice receipt, and signed music composition
// receipt into a Tier-E shot receipt. Refuses every unsigned
// upstream and every chain mismatch with Ns-stamped reasons.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Music.V1.Receipt;
using SharedLibrary.Intelligence.Tiers.A.V1.Voice;
using SharedLibrary.Intelligence.Tiers.E.V1.Rig;
using SharedLibrary.Intelligence.Tiers.E.V1.Scene;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Shot;

public static class TierEShotReceiptSigner
{
    public const string Ns = "cinema.tier.e.real.shot.sign";

    public static TierEShotReceipt Assemble(
        string shotId,
        TierESceneRequest signedScene,
        TierERigReceipt signedRig,
        ImmutableArray<TierEFrameReceipt> signedFrames,
        TierAVoiceReceipt signedVoice,
        MusicCompositionReceipt signedMusic,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(shotId);
        ArgumentNullException.ThrowIfNull(signedScene);
        ArgumentNullException.ThrowIfNull(signedRig);
        ArgumentNullException.ThrowIfNull(signedVoice);
        ArgumentNullException.ThrowIfNull(signedMusic);

        if (!TierESceneRequestSigner.Verify(signedScene, eExp, n))
            throw new InvalidOperationException(Reason("scene-request-unsigned"));
        if (!TierERigReceiptSigner.Verify(signedRig, eExp, n))
            throw new InvalidOperationException(Reason("rig-unsigned"));
        if (!string.Equals(signedRig.SceneRequestHashBlake2b, signedScene.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("scene-rig-mismatch"));

        if (signedFrames.IsDefault) throw new InvalidOperationException(Reason("frames-default"));
        if (signedFrames.Length == 0) throw new InvalidOperationException(Reason("frames-empty"));
        if (signedFrames.Length != signedScene.FrameCount)
            throw new InvalidOperationException(Reason("frames-count-mismatch"));

        for (int i = 0; i < signedFrames.Length; i++)
        {
            var f = signedFrames[i];
            if (!TierEFrameReceiptSigner.Verify(f, eExp, n))
                throw new InvalidOperationException(Reason("frame-unsigned"));
            if (!string.Equals(f.RequestHashBlake2b, signedScene.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Reason("frame-scene-mismatch"));
            if (f.FrameIndex != i)
                throw new InvalidOperationException(Reason("frame-index-non-sequential"));
        }

        if (!TierAVoiceReceiptSigner.Verify(signedVoice, eExp, n))
            throw new InvalidOperationException(Reason("voice-unsigned"));
        if (!MusicCompositionReceiptSigner.Verify(signedMusic, eExp, n))
            throw new InvalidOperationException(Reason("music-unsigned"));

        var framesMerkle = ComputeFramesMerkle(signedFrames);

        return new TierEShotReceipt(
            Schema: TierEShotReceipt.SchemaTag,
            ShotId: shotId,
            SceneRequestHashBlake2b: signedScene.RequestHashBlake2b,
            RigReceiptHashBlake2b: signedRig.ReceiptHashBlake2b,
            FramesMerkleHashBlake2b: framesMerkle,
            FrameCount: signedFrames.Length,
            VoiceReceiptHashBlake2b: signedVoice.ReceiptHashBlake2b,
            MusicCompositionReceiptHashBlake2b: signedMusic.ReceiptHashBlake2b,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static string ComputeFramesMerkle(ImmutableArray<TierEFrameReceipt> signedFrames)
    {
        var sb = new StringBuilder();
        sb.Append("tier-e-frames:");
        sb.Append(signedFrames.Length.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < signedFrames.Length; i++)
        {
            sb.Append('|');
            sb.Append(signedFrames[i].ReceiptHashBlake2b);
        }
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    public static byte[] CanonicalJson(TierEShotReceipt receipt)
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

    public static TierEShotReceipt Sign(TierEShotReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierEShotReceipt receipt, BigInteger eExp, BigInteger n)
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

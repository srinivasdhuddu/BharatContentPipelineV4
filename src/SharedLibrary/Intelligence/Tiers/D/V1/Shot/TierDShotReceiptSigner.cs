// Bharat Cinema OS Â· E4.D5 â€” Tier-D shot receipt signer.
//
// Pure-static. Chains signed filler placement, ordered signed
// Tier-D images, signed Tier A voice, and signed music
// composition. Refuses every unsigned upstream and every chain
// mismatch with Ns-stamped reasons.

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
using SharedLibrary.Intelligence.Tiers.D.V1.Filler;
using SharedLibrary.Intelligence.Tiers.D.V1.Image;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Shot;

public static class TierDShotReceiptSigner
{
    public const string Ns = "cinema.tier.d.real.shot.sign";

    public static TierDShotReceipt Assemble(
        string shotId,
        TierDFillerPlacementReceipt signedPlacement,
        ImmutableArray<TierDImageReceipt> signedImages,
        TierAVoiceReceipt signedVoice,
        MusicCompositionReceipt signedMusic,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(shotId);
        ArgumentNullException.ThrowIfNull(signedPlacement);
        ArgumentNullException.ThrowIfNull(signedVoice);
        ArgumentNullException.ThrowIfNull(signedMusic);

        if (!TierDFillerPlacementReceiptSigner.Verify(signedPlacement, eExp, n))
            throw new InvalidOperationException(Reason("placement-unsigned"));
        if (!string.Equals(signedPlacement.ShotId, shotId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("placement-shot-mismatch"));

        if (signedImages.IsDefault) throw new InvalidOperationException(Reason("images-default"));
        if (signedImages.Length == 0) throw new InvalidOperationException(Reason("images-empty"));
        if (signedImages.Length != signedPlacement.Panels.Length)
            throw new InvalidOperationException(Reason("images-placement-count-mismatch"));

        for (int i = 0; i < signedImages.Length; i++)
        {
            var img = signedImages[i];
            if (!TierDImageReceiptSigner.Verify(img, eExp, n))
                throw new InvalidOperationException(Reason("image-unsigned"));
            if (!string.Equals(signedPlacement.Panels[i].ImageReceiptHashBlake2b, img.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Reason("placement-image-hash-mismatch"));
        }

        if (!TierAVoiceReceiptSigner.Verify(signedVoice, eExp, n))
            throw new InvalidOperationException(Reason("voice-unsigned"));
        if (!MusicCompositionReceiptSigner.Verify(signedMusic, eExp, n))
            throw new InvalidOperationException(Reason("music-unsigned"));

        var imagesMerkle = ComputeImagesMerkle(signedImages);

        return new TierDShotReceipt(
            Schema: TierDShotReceipt.SchemaTag,
            ShotId: shotId,
            PlacementReceiptHashBlake2b: signedPlacement.ReceiptHashBlake2b,
            ImagesMerkleHashBlake2b: imagesMerkle,
            ImageCount: signedImages.Length,
            VoiceReceiptHashBlake2b: signedVoice.ReceiptHashBlake2b,
            MusicCompositionReceiptHashBlake2b: signedMusic.ReceiptHashBlake2b,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static string ComputeImagesMerkle(ImmutableArray<TierDImageReceipt> signedImages)
    {
        var sb = new StringBuilder();
        sb.Append("tier-d-images:");
        sb.Append(signedImages.Length.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < signedImages.Length; i++)
        {
            sb.Append('|');
            sb.Append(signedImages[i].ReceiptHashBlake2b);
        }
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    public static byte[] CanonicalJson(TierDShotReceipt receipt)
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

    public static TierDShotReceipt Sign(TierDShotReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierDShotReceipt receipt, BigInteger eExp, BigInteger n)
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

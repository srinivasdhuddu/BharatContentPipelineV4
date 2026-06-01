// Bharat Cinema OS Â· E1.T5 â€” Tier A shot receipt signer.
//
// Pure-static. Refuses any unsigned upstream (frame / voice /
// music) with a Ns-stamped reason. Frames aggregate hash is
// Blake2b-256 over UTF-8 concatenation of each frame's
// ReceiptHashBlake2b (order-preserving â€” reorder yields a
// different aggregate).

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Music.V1.Receipt;
using SharedLibrary.Intelligence.Tiers.A.V1.Frame;
using SharedLibrary.Intelligence.Tiers.A.V1.Voice;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Shot;

public static class TierAShotReceiptSigner
{
    public const string Ns = "cinema.tier.a.real.shot.sign";

    public static TierAShotReceipt Assemble(
        string shotId,
        ImmutableArray<TierAFrameReceipt> signedFrames,
        TierAVoiceReceipt signedVoice,
        MusicCompositionReceipt signedMusic,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(shotId);
        ArgumentNullException.ThrowIfNull(signedVoice);
        ArgumentNullException.ThrowIfNull(signedMusic);

        if (signedFrames.IsDefault)
            throw new InvalidOperationException(Reason("frames-default"));
        if (signedFrames.Length == 0)
            throw new InvalidOperationException(Reason("frames-empty"));

        for (int i = 0; i < signedFrames.Length; i++)
        {
            var f = signedFrames[i];
            if (f is null || !TierAFrameReceiptSigner.Verify(f, eExp, n))
                throw new InvalidOperationException(Reason("frame-unsigned"));
        }

        if (!TierAVoiceReceiptSigner.Verify(signedVoice, eExp, n))
            throw new InvalidOperationException(Reason("voice-unsigned"));
        if (!MusicCompositionReceiptSigner.Verify(signedMusic, eExp, n))
            throw new InvalidOperationException(Reason("music-unsigned"));

        var sb = new StringBuilder(signedFrames.Length * 65);
        for (int i = 0; i < signedFrames.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(signedFrames[i].ReceiptHashBlake2b);
        }
        var aggHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);
        string aggHashHex = Convert.ToHexString(aggHash.Digest);

        return new TierAShotReceipt(
            Schema: TierAShotReceipt.SchemaTag,
            ShotId: shotId,
            FrameReceiptsAggregateHashBlake2b: aggHashHex,
            VoiceReceiptHashBlake2b: signedVoice.ReceiptHashBlake2b,
            MusicCompositionReceiptHashBlake2b: signedMusic.ReceiptHashBlake2b,
            FrameCount: signedFrames.Length,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TierAShotReceipt receipt)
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

    public static TierAShotReceipt Sign(TierAShotReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierAShotReceipt receipt, BigInteger eExp, BigInteger n)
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

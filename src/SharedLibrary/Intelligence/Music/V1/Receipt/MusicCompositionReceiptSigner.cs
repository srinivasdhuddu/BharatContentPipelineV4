// Bharat Cinema OS · E7.M5 — Music composition receipt signer.
//
// Mirrors all existing signers (MotifIdentitySigner /
// MotifArrangementSigner / StemRenderReceiptSigner / MixPolicySigner
// / AssetLedgerSigner / SelfCertReceiptSigner).
//
// Assemble() chains the five Blake2b-256 hashes from each upstream
// signed artefact. Mixed-audio hash is computed in-line over the
// little-endian int16 sample stream.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Music.V1.Mix;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using SharedLibrary.Intelligence.Music.V1.Stem;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Music.V1.Receipt;

public static class MusicCompositionReceiptSigner
{
    public const string Ns = "cinema.music.real.receipt.sign";

    public static byte[] CanonicalJson(MusicCompositionReceipt r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static MusicCompositionReceipt Sign(MusicCompositionReceipt r, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        byte[] bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return r with { ReceiptHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(MusicCompositionReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    /// <summary>
    /// Build an unsigned <see cref="MusicCompositionReceipt"/> from the
    /// already-signed upstream artefacts plus the mixed audio. Caller
    /// invokes <see cref="Sign"/>.
    /// </summary>
    public static MusicCompositionReceipt Assemble(
        MotifIdentity motif,
        MotifArrangement arrangement,
        StemRenderReceipt stemReceipt,
        MixPolicy mixPolicy,
        MixedBuffer mixedAudio)
    {
        ArgumentNullException.ThrowIfNull(motif);
        ArgumentNullException.ThrowIfNull(arrangement);
        ArgumentNullException.ThrowIfNull(stemReceipt);
        ArgumentNullException.ThrowIfNull(mixPolicy);
        ArgumentNullException.ThrowIfNull(mixedAudio);
        if (string.IsNullOrEmpty(motif.MotifHashBlake2b))
            throw new InvalidOperationException($"{Ns}|motif-unsigned");
        if (string.IsNullOrEmpty(arrangement.ArrangementHashBlake2b))
            throw new InvalidOperationException($"{Ns}|arrangement-unsigned");
        if (string.IsNullOrEmpty(stemReceipt.ReceiptHashBlake2b))
            throw new InvalidOperationException($"{Ns}|stem-receipt-unsigned");
        if (string.IsNullOrEmpty(mixPolicy.PolicyHashBlake2b))
            throw new InvalidOperationException($"{Ns}|mix-policy-unsigned");

        byte[] raw = new byte[mixedAudio.Samples16.Length * 2];
        for (int i = 0; i < mixedAudio.Samples16.Length; i++)
        {
            short s = mixedAudio.Samples16[i];
            raw[i * 2] = (byte)(s & 0xFF);
            raw[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }
        var audioHash = Blake2bHash.Hash(raw, 32);

        return new MusicCompositionReceipt(
            Schema: MusicCompositionReceipt.SchemaTag,
            MotifId: motif.MotifId,
            MotifHashBlake2b: motif.MotifHashBlake2b,
            ArrangementHashBlake2b: arrangement.ArrangementHashBlake2b,
            StemRenderReceiptHashBlake2b: stemReceipt.ReceiptHashBlake2b,
            MixPolicyHashBlake2b: mixPolicy.PolicyHashBlake2b,
            MixedAudioHashBlake2b: Convert.ToHexString(audioHash.Digest),
            SampleRateHz: mixedAudio.SampleRateHz,
            SampleCount: mixedAudio.Samples16.Length,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

// Bharat Cinema OS Â· E1.T4 â€” Tier A voice receipt signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.A.V1.Voice;

public static class TierAVoiceReceiptSigner
{
    public const string Ns = "cinema.tier.a.real.voice.receipt.sign";

    /// <summary>
    /// Build an unsigned receipt from a signed request + rendered
    /// int16 mono PCM samples. Refuses unsigned request with a
    /// Ns-stamped reason. Samples are hashed as little-endian int16.
    /// </summary>
    public static TierAVoiceReceipt Assemble(
        TierAVoiceRequest signedRequest,
        ImmutableArray<short> samples16,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        if (samples16.IsDefault)
            throw new InvalidOperationException(Reason("samples-default"));
        if (!TierAVoiceRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unsigned"));

        var le = ToLittleEndianBytes(samples16);
        var bytesHash = Blake2bHash.Hash(le, 32);
        string bytesHashHex = Convert.ToHexString(bytesHash.Digest);

        return new TierAVoiceReceipt(
            Schema: TierAVoiceReceipt.SchemaTag,
            RequestHashBlake2b: signedRequest.RequestHashBlake2b,
            AudioBytesHashBlake2b: bytesHashHex,
            SampleCount: samples16.Length,
            SampleRateHz: signedRequest.SampleRateHz,
            Channels: 1,
            VoiceTag: signedRequest.VoiceTag,
            LanguageTag: signedRequest.LanguageTag,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TierAVoiceReceipt receipt)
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

    public static TierAVoiceReceipt Sign(TierAVoiceReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierAVoiceReceipt receipt, BigInteger eExp, BigInteger n)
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

    public static byte[] ToLittleEndianBytes(ImmutableArray<short> samples16)
    {
        if (samples16.IsDefault) throw new InvalidOperationException(Reason("samples-default"));
        var bytes = new byte[samples16.Length * 2];
        for (int i = 0; i < samples16.Length; i++)
        {
            var s = samples16[i];
            bytes[2 * i] = (byte)(s & 0xFF);
            bytes[2 * i + 1] = (byte)((s >> 8) & 0xFF);
        }
        return bytes;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

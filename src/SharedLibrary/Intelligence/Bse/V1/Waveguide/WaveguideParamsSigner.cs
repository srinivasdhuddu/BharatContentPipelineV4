// Bharat Cinema OS · N7 sub-step N7.3 · WaveguideParamsSigner.
//
// NES signer with structural Assemble validation.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bse.V1.Waveguide;

public static class WaveguideParamsSigner
{
    public const string Ns = "cinema.bse.waveguide.params";

    public const int SampleRate22k = 22050;
    public const int SampleRate44k = 44100;
    public const int SampleRate48k = 48000;

    public static WaveguideParams Assemble(
        string instrumentTag,
        int    sampleRate,
        int    channelCount,
        string paramsBodyJson)
    {
        if (!WaveguideInstrumentTag.IsInCatalogue(instrumentTag))
            throw new InvalidOperationException(Reason("instrument-tag-not-in-catalogue"));
        if (sampleRate != SampleRate22k && sampleRate != SampleRate44k && sampleRate != SampleRate48k)
            throw new InvalidOperationException(Reason("sample-rate-not-allowed"));
        if (channelCount != 1 && channelCount != 2)
            throw new InvalidOperationException(Reason("channel-count-not-allowed"));
        if (string.IsNullOrWhiteSpace(paramsBodyJson))
            throw new InvalidOperationException(Reason("params-body-empty"));

        return new WaveguideParams(
            Schema:            WaveguideParams.SchemaTag,
            InstrumentTag:     instrumentTag,
            SampleRate:        sampleRate,
            ChannelCount:      channelCount,
            ParamsBodyJson:    paramsBodyJson,
            ParamsHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(WaveguideParams r)
    {
        var stripped = r with { ParamsHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
            NumberHandling       = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static WaveguideParams Sign(WaveguideParams r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ParamsHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WaveguideParams r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ParamsHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ParamsHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

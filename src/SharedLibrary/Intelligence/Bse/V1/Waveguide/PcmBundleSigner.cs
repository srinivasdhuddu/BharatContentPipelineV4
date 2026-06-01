// Bharat Cinema OS · N7 sub-step N7.5 · PcmBundleSigner.
//
// NES signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bse.V1.Waveguide;

public static class PcmBundleSigner
{
    public const string Ns = "cinema.bse.pcm";

    public static PcmBundle Assemble(
        string sceneNodeId,
        string scoreHashBlake2b,
        string paramsHashBlake2b,
        string instrumentTag,
        int    sampleRate,
        int    channelCount,
        int    sampleCount,
        long   seed,
        string pcmHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(sceneNodeId))       throw new InvalidOperationException(Reason("scene-node-id-empty"));
        if (string.IsNullOrEmpty(scoreHashBlake2b))       throw new InvalidOperationException(Reason("score-hash-empty"));
        if (string.IsNullOrEmpty(paramsHashBlake2b))      throw new InvalidOperationException(Reason("params-hash-empty"));
        if (string.IsNullOrWhiteSpace(instrumentTag))     throw new InvalidOperationException(Reason("instrument-tag-empty"));
        if (sampleRate <= 0)                              throw new InvalidOperationException(Reason("sample-rate-non-positive"));
        if (channelCount != 1 && channelCount != 2)      throw new InvalidOperationException(Reason("channel-count-not-allowed"));
        if (sampleCount <= 0)                             throw new InvalidOperationException(Reason("sample-count-non-positive"));
        if (string.IsNullOrEmpty(pcmHashBlake2b))         throw new InvalidOperationException(Reason("pcm-hash-empty"));

        return new PcmBundle(
            Schema:            PcmBundle.SchemaTag,
            SceneNodeId:       sceneNodeId,
            ScoreHashBlake2b:  scoreHashBlake2b,
            ParamsHashBlake2b: paramsHashBlake2b,
            InstrumentTag:     instrumentTag,
            SampleRate:        sampleRate,
            ChannelCount:      channelCount,
            SampleCount:       sampleCount,
            Seed:              seed,
            PcmHashBlake2b:    pcmHashBlake2b,
            BundleHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(PcmBundle r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static PcmBundle Sign(PcmBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PcmBundle r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

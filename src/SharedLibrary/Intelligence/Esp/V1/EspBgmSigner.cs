// Bharat Cinema OS · E38 — ESP signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Esp.V1;

public static class EspBgmSigner
{
    public const string Ns = "cinema.esp.bgm";

    /// <summary>
    /// Deterministic BGM-physics map:
    ///   AmbientBass         = grief·0.5 + warPressure·0.3 + tension·0.2
    ///   ReverbDepth         = divinity·0.5 + awe·0.5
    ///   HarmonicInstability = fear·0.4 + warPressure·0.4 + tension·0.2
    ///   SilenceDistribution = intimacy·0.5 + (1-tension)·0.3 + divinity·0.2
    /// </summary>
    public static EspBgmReceipt Assemble(
        EnsEmotionalTensor tensor,
        string storyAxisTag,
        string nativityAxisTag)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(tensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));

        var bass = Clamp(tensor.Grief * 0.5 + tensor.WarPressure * 0.3 + tensor.Tension * 0.2);
        var reverb = Clamp(tensor.Divinity * 0.5 + tensor.Awe * 0.5);
        var instability = Clamp(tensor.Fear * 0.4 + tensor.WarPressure * 0.4 + tensor.Tension * 0.2);
        var silence = Clamp(tensor.Intimacy * 0.5 + (1.0 - tensor.Tension) * 0.3 + tensor.Divinity * 0.2);

        return new EspBgmReceipt(
            Schema: EspBgmReceipt.SchemaTag,
            BeatId: tensor.BeatId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            AmbientBass: bass,
            ReverbDepth: reverb,
            HarmonicInstability: instability,
            SilenceDistribution: silence,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            BgmHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Clamp(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    private static byte[] CanonicalJson(EspBgmReceipt r)
    {
        var stripped = r with { BgmHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static EspBgmReceipt Sign(EspBgmReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BgmHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EspBgmReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BgmHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BgmHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

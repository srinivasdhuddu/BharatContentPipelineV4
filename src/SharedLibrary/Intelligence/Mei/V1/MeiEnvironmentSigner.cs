// Bharat Cinema OS · E36 — MEI signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Mei.V1;

public static class MeiEnvironmentSigner
{
    public const string Ns = "cinema.mei.environment";

    /// <summary>
    /// Deterministic environment-reaction map:
    ///   WindIntensity        = warPressure·0.6 + tension·0.4
    ///   ParticleDensity      = awe·0.5 + grief·0.3 + warPressure·0.2
    ///   VolumetricFogDensity = grief·0.5 + fear·0.3 + (1-divinity)·0.2
    ///   WaterTurbulence      = fear·0.5 + warPressure·0.5
    ///   LightDensity         = divinity·0.5 + hope·0.5
    /// </summary>
    public static MeiEnvironmentReceipt Assemble(
        EnsEmotionalTensor tensor,
        string storyAxisTag,
        string nativityAxisTag)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(tensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));

        var wind = Clamp(tensor.WarPressure * 0.6 + tensor.Tension * 0.4);
        var particles = Clamp(tensor.Awe * 0.5 + tensor.Grief * 0.3 + tensor.WarPressure * 0.2);
        var fog = Clamp(tensor.Grief * 0.5 + tensor.Fear * 0.3 + (1.0 - tensor.Divinity) * 0.2);
        var water = Clamp(tensor.Fear * 0.5 + tensor.WarPressure * 0.5);
        var light = Clamp(tensor.Divinity * 0.5 + tensor.Hope * 0.5);

        return new MeiEnvironmentReceipt(
            Schema: MeiEnvironmentReceipt.SchemaTag,
            BeatId: tensor.BeatId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            WindIntensity: wind,
            ParticleDensity: particles,
            VolumetricFogDensity: fog,
            WaterTurbulence: water,
            LightDensity: light,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            EnvironmentHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Clamp(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    private static byte[] CanonicalJson(MeiEnvironmentReceipt r)
    {
        var stripped = r with { EnvironmentHashBlake2b = "", SignatureHex = "" };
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

    public static MeiEnvironmentReceipt Sign(MeiEnvironmentReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            EnvironmentHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MeiEnvironmentReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.EnvironmentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.EnvironmentHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

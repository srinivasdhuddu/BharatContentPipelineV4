// Bharat Cinema OS · E45 — RVI signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rvi.V1;

public static class RviVfxSigner
{
    public const string Ns = "cinema.rvi.vfx";

    /// <summary>
    /// Runtime-emergent VFX from ENS tensor (No-Illusion E33
    /// requires VfxKind=runtime-emergent — comping forbidden).
    ///   AuraIntensity        = divinity·0.5 + awe·0.5
    ///   ParticleEmission     = war·0.4 + tension·0.3 + fear·0.3
    ///   VolumetricEnergy     = awe·0.4 + divinity·0.3 + grief·0.3
    ///   DestructionIntensity = war·0.6 + fear·0.4
    /// </summary>
    public static RviVfxReceipt Assemble(
        EnsEmotionalTensor tensor,
        string storyAxisTag,
        string nativityAxisTag)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(tensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));

        var aura = Clamp(tensor.Divinity * 0.5 + tensor.Awe * 0.5);
        var particles = Clamp(tensor.WarPressure * 0.4 + tensor.Tension * 0.3 + tensor.Fear * 0.3);
        var volumetric = Clamp(tensor.Awe * 0.4 + tensor.Divinity * 0.3 + tensor.Grief * 0.3);
        var destruction = Clamp(tensor.WarPressure * 0.6 + tensor.Fear * 0.4);

        return new RviVfxReceipt(
            Schema: RviVfxReceipt.SchemaTag,
            BeatId: tensor.BeatId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            AuraIntensity: aura,
            ParticleEmission: particles,
            VolumetricEnergy: volumetric,
            DestructionIntensity: destruction,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            VfxHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Clamp(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    private static byte[] CanonicalJson(RviVfxReceipt r)
    {
        var stripped = r with { VfxHashBlake2b = "", SignatureHex = "" };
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

    public static RviVfxReceipt Sign(RviVfxReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            VfxHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RviVfxReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.VfxHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.VfxHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

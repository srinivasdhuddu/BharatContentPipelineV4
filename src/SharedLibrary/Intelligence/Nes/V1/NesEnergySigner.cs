// Bharat Cinema OS · E43 — NES signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Nes.V1;

public static class NesEnergySigner
{
    public const string Ns = "cinema.nes.energy";

    /// <summary>
    /// Per-tick increments derived from ENS tensor, all scaled by
    /// <see cref="NesEnergyReceipt.IncrementScale"/>:
    ///   ΔTension  = (tension·0.4 + fear·0.3 + war·0.3)         · 0.1
    ///   ΔMythology = (divinity·0.5 + awe·0.5)                  · 0.1
    ///   ΔSymbolic  = (grief·0.4 + intimacy·0.3 + hope·0.3)     · 0.1
    /// </summary>
    public static (double dT, double dM, double dS) Increments(EnsEmotionalTensor t) =>
    (
        Clamp(t.Tension * 0.4 + t.Fear * 0.3 + t.WarPressure * 0.3, 0, 1) * NesEnergyReceipt.IncrementScale,
        Clamp(t.Divinity * 0.5 + t.Awe * 0.5, 0, 1)                       * NesEnergyReceipt.IncrementScale,
        Clamp(t.Grief * 0.4 + t.Intimacy * 0.3 + t.Hope * 0.3, 0, 1)      * NesEnergyReceipt.IncrementScale
    );

    public static NesEnergyReceipt Assemble(
        EnsEmotionalTensor tensor,
        string storyAxisTag,
        string nativityAxisTag,
        double tensionPrior,
        double mythologyPrior,
        double symbolicGravityPrior)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(tensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));
        RangeCheck(tensionPrior, "tension-prior");
        RangeCheck(mythologyPrior, "mythology-prior");
        RangeCheck(symbolicGravityPrior, "symbolic-gravity-prior");

        var (dT, dM, dS) = Increments(tensor);
        var postT = Clamp(tensionPrior + dT, 0, 1);
        var postM = Clamp(mythologyPrior + dM, 0, 1);
        var postS = Clamp(symbolicGravityPrior + dS, 0, 1);

        var crossedT = tensionPrior < NesEnergyReceipt.EmergenceThreshold && postT >= NesEnergyReceipt.EmergenceThreshold;
        var crossedM = mythologyPrior < NesEnergyReceipt.EmergenceThreshold && postM >= NesEnergyReceipt.EmergenceThreshold;
        var crossedS = symbolicGravityPrior < NesEnergyReceipt.EmergenceThreshold && postS >= NesEnergyReceipt.EmergenceThreshold;

        return new NesEnergyReceipt(
            Schema: NesEnergyReceipt.SchemaTag,
            BeatId: tensor.BeatId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            TensionPrior: tensionPrior,
            MythologyPrior: mythologyPrior,
            SymbolicGravityPrior: symbolicGravityPrior,
            TensionIncrement: dT,
            MythologyIncrement: dM,
            SymbolicGravityIncrement: dS,
            TensionPosterior: postT,
            MythologyPosterior: postM,
            SymbolicGravityPosterior: postS,
            TensionThresholdCrossed: crossedT,
            MythologyThresholdCrossed: crossedM,
            SymbolicGravityThresholdCrossed: crossedS,
            EmergentSceneTriggered: crossedT || crossedM || crossedS,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            EnergyHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

    private static void RangeCheck(double v, string name)
    {
        if (!double.IsFinite(v)) throw new InvalidOperationException(Reason($"{name}-non-finite"));
        if (v < 0.0 || v > 1.0) throw new InvalidOperationException(Reason($"{name}-out-of-range"));
    }

    private static byte[] CanonicalJson(NesEnergyReceipt r)
    {
        var stripped = r with { EnergyHashBlake2b = "", SignatureHex = "" };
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

    public static NesEnergyReceipt Sign(NesEnergyReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            EnergyHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(NesEnergyReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.EnergyHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.EnergyHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

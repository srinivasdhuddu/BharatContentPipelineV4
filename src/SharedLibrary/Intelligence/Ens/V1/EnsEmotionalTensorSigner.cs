// Bharat Cinema OS · E34 — Emotional tensor signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ens.V1;

public static class EnsEmotionalTensorSigner
{
    public const string Ns = "cinema.ens.tensor";

    public static EnsEmotionalTensor Assemble(
        string beatId,
        double tension, double divinity, double grief, double intimacy,
        double awe, double fear, double hope, double warPressure)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        Check(tension, "tension");
        Check(divinity, "divinity");
        Check(grief, "grief");
        Check(intimacy, "intimacy");
        Check(awe, "awe");
        Check(fear, "fear");
        Check(hope, "hope");
        Check(warPressure, "war-pressure");

        return new EnsEmotionalTensor(
            BeatId: beatId,
            Tension: tension, Divinity: divinity, Grief: grief, Intimacy: intimacy,
            Awe: awe, Fear: fear, Hope: hope, WarPressure: warPressure,
            TensorHashBlake2b: "", SignatureHex: "");
    }

    private static void Check(double v, string axis)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) throw new InvalidOperationException(Reason(axis + "-not-finite"));
        if (v < 0.0 || v > 1.0) throw new InvalidOperationException(Reason(axis + "-out-of-range"));
    }

    private static byte[] CanonicalJson(EnsEmotionalTensor r)
    {
        var stripped = r with { TensorHashBlake2b = "", SignatureHex = "" };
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

    public static EnsEmotionalTensor Sign(EnsEmotionalTensor r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            TensorHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EnsEmotionalTensor r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.TensorHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    /// <summary>
    /// Deterministic seedable sampler: derives a tensor from
    /// (beatId, seed) via Blake2b-folded axis values. Same inputs → same tensor.
    /// </summary>
    public static EnsEmotionalTensor Sample(string beatId, long seed)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        return new EnsEmotionalTensor(
            BeatId: beatId,
            Tension: Axis(beatId, seed, "tension"),
            Divinity: Axis(beatId, seed, "divinity"),
            Grief: Axis(beatId, seed, "grief"),
            Intimacy: Axis(beatId, seed, "intimacy"),
            Awe: Axis(beatId, seed, "awe"),
            Fear: Axis(beatId, seed, "fear"),
            Hope: Axis(beatId, seed, "hope"),
            WarPressure: Axis(beatId, seed, "war-pressure"),
            TensorHashBlake2b: "", SignatureHex: "");
    }

    private static double Axis(string beatId, long seed, string axis)
    {
        var payload = "cinema.ens.tensor:" + beatId + ":" + seed.ToString(CultureInfo.InvariantCulture) + ":" + axis;
        var hash = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(payload), 32);
        // Fold first 8 bytes to ulong then scale into [0,1].
        ulong u = 0;
        for (var i = 0; i < 8; i++) u = (u << 8) | hash.Digest[i];
        return (u / (double)ulong.MaxValue);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

// Bharat Cinema OS · E46 — ETS signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ets.V1;

public static class EtsTimeSigner
{
    public const string Ns = "cinema.ets.time";

    /// <summary>
    /// Stretch score in [-1,+1]:
    ///   s = clamp(grief·0.4 + tension·0.3 + fear·0.3 - hope·0.5)
    /// Dilation multiplier = 2^s, so:
    ///   s = -1 → 0.5× (compressed)
    ///   s =  0 → 1.0× (real time)
    ///   s = +1 → 2.0× (dilated)
    /// </summary>
    public static double StretchScore(EnsEmotionalTensor t) =>
        Clamp(t.Grief * 0.4 + t.Tension * 0.3 + t.Fear * 0.3 - t.Hope * 0.5,
              EtsTimeReceipt.StretchScoreMin, EtsTimeReceipt.StretchScoreMax);

    public static double Multiplier(double stretchScore) => Math.Pow(2.0, stretchScore);

    public static EtsTimeReceipt Assemble(
        EnsEmotionalTensor tensor,
        string storyAxisTag,
        string nativityAxisTag,
        double baseDurationSeconds)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(tensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));
        if (!(baseDurationSeconds > 0.0) || double.IsInfinity(baseDurationSeconds))
            throw new InvalidOperationException(Reason("base-duration-non-positive"));

        var stretch = StretchScore(tensor);
        var multiplier = Multiplier(stretch);
        var dilated = baseDurationSeconds * multiplier;

        return new EtsTimeReceipt(
            Schema: EtsTimeReceipt.SchemaTag,
            BeatId: tensor.BeatId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            BaseDurationSeconds: baseDurationSeconds,
            StretchScore: stretch,
            DilationMultiplier: multiplier,
            DilatedDurationSeconds: dilated,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            TimeHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

    private static byte[] CanonicalJson(EtsTimeReceipt r)
    {
        var stripped = r with { TimeHashBlake2b = "", SignatureHex = "" };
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

    public static EtsTimeReceipt Sign(EtsTimeReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            TimeHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EtsTimeReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.TimeHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.TimeHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

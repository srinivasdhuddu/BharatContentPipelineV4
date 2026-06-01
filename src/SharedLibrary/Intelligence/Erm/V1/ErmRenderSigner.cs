// Bharat Cinema OS · E41 — ERM signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Erm.V1;

public static class ErmRenderSigner
{
    public const string Ns = "cinema.erm.render";

    /// <summary>
    /// Deterministic renderer-bias map:
    ///   LightingDiffusion = divinity·0.5 + awe·0.3 + (1-tension)·0.2
    ///   ShadowStability   = (1-fear)·0.5 + (1-warPressure)·0.5
    ///   ColorBreathing    = intimacy·0.4 + hope·0.3 + divinity·0.3
    ///   DepthFalloff      = grief·0.4 + fear·0.4 + (1-hope)·0.2
    /// </summary>
    public static ErmRenderReceipt Assemble(
        EnsEmotionalTensor tensor,
        string storyAxisTag,
        string nativityAxisTag)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(tensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));

        var diffusion = Clamp(tensor.Divinity * 0.5 + tensor.Awe * 0.3 + (1.0 - tensor.Tension) * 0.2);
        var shadow = Clamp((1.0 - tensor.Fear) * 0.5 + (1.0 - tensor.WarPressure) * 0.5);
        var color = Clamp(tensor.Intimacy * 0.4 + tensor.Hope * 0.3 + tensor.Divinity * 0.3);
        var depth = Clamp(tensor.Grief * 0.4 + tensor.Fear * 0.4 + (1.0 - tensor.Hope) * 0.2);

        return new ErmRenderReceipt(
            Schema: ErmRenderReceipt.SchemaTag,
            BeatId: tensor.BeatId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            LightingDiffusion: diffusion,
            ShadowStability: shadow,
            ColorBreathing: color,
            DepthFalloff: depth,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            RenderHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Clamp(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    private static byte[] CanonicalJson(ErmRenderReceipt r)
    {
        var stripped = r with { RenderHashBlake2b = "", SignatureHex = "" };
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

    public static ErmRenderReceipt Sign(ErmRenderReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RenderHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ErmRenderReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RenderHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RenderHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

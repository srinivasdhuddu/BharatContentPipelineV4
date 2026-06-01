// Bharat Cinema OS · E39 — CMR signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cmr.V1;

public static class CmrResidueSigner
{
    public const string Ns = "cinema.cmr.residue";

    /// <summary>
    /// Deterministic residue map:
    ///   PacingSlowdown      = grief·0.5 + fear·0.3 + war·0.2
    ///   PaletteDesaturation = grief·0.5 + (1-divinity)·0.3 + (1-hope)·0.2
    ///   MusicRestraint      = grief·0.4 + (1-tension)·0.3 + intimacy·0.3
    ///   BiasMagnitude       = (grief + fear + war) / 3
    /// </summary>
    public static CmrResidueReceipt Assemble(
        EnsEmotionalTensor sourceTensor,
        string storyAxisTag,
        string nativityAxisTag)
    {
        ArgumentNullException.ThrowIfNull(sourceTensor);
        if (string.IsNullOrWhiteSpace(sourceTensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (string.IsNullOrEmpty(sourceTensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));

        var pacing = Clamp(sourceTensor.Grief * 0.5 + sourceTensor.Fear * 0.3 + sourceTensor.WarPressure * 0.2);
        var palette = Clamp(sourceTensor.Grief * 0.5 + (1.0 - sourceTensor.Divinity) * 0.3 + (1.0 - sourceTensor.Hope) * 0.2);
        var music = Clamp(sourceTensor.Grief * 0.4 + (1.0 - sourceTensor.Tension) * 0.3 + sourceTensor.Intimacy * 0.3);
        var bias = Clamp((sourceTensor.Grief + sourceTensor.Fear + sourceTensor.WarPressure) / 3.0);

        return new CmrResidueReceipt(
            Schema: CmrResidueReceipt.SchemaTag,
            SourceBeatId: sourceTensor.BeatId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            PacingSlowdown: pacing,
            PaletteDesaturation: palette,
            MusicRestraint: music,
            BiasMagnitude: bias,
            SourceTensorHashBlake2b: sourceTensor.TensorHashBlake2b,
            ResidueHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Clamp(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    private static byte[] CanonicalJson(CmrResidueReceipt r)
    {
        var stripped = r with { ResidueHashBlake2b = "", SignatureHex = "" };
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

    public static CmrResidueReceipt Sign(CmrResidueReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ResidueHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CmrResidueReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ResidueHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ResidueHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

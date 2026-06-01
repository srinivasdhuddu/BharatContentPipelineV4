// Bharat Cinema OS · E35 — CMS deterministic mapper + signer.
// Pure function: EnsEmotionalTensor → CmsRigCurveReceipt.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cms.V1;

public static class CmsRigCurveSigner
{
    public const string Ns = "cinema.cms.rigcurve";

    /// <summary>
    /// Deterministic emotional-biomechanics map.
    ///   ShoulderWeight       := clamp(Grief * 0.6 + WarPressure * 0.4)
    ///   BreathingDepth       := clamp(Tension * 0.5 + Fear * 0.5)
    ///   EyeFixation          := clamp(Awe * 0.5 + Divinity * 0.5)
    ///   GestureHesitation    := clamp(Fear * 0.6 + Intimacy * 0.4)
    ///   BalanceInstability   := clamp(WarPressure * 0.5 + Tension * 0.3 + (1 - Hope) * 0.2)
    /// </summary>
    public static CmsRigCurveReceipt Assemble(EnsEmotionalTensor tensor, string embodimentId)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(tensor.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(embodimentId)) throw new InvalidOperationException(Reason("embodiment-id-empty"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("source-tensor-unsigned"));

        var shoulder = Clamp(tensor.Grief * 0.6 + tensor.WarPressure * 0.4);
        var breathing = Clamp(tensor.Tension * 0.5 + tensor.Fear * 0.5);
        var eye = Clamp(tensor.Awe * 0.5 + tensor.Divinity * 0.5);
        var gesture = Clamp(tensor.Fear * 0.6 + tensor.Intimacy * 0.4);
        var balance = Clamp(tensor.WarPressure * 0.5 + tensor.Tension * 0.3 + (1.0 - tensor.Hope) * 0.2);

        return new CmsRigCurveReceipt(
            Schema: CmsRigCurveReceipt.SchemaTag,
            BeatId: tensor.BeatId,
            EmbodimentId: embodimentId,
            ShoulderWeight: shoulder,
            BreathingDepth: breathing,
            EyeFixation: eye,
            GestureHesitation: gesture,
            BalanceInstability: balance,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            CurveHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Clamp(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    private static byte[] CanonicalJson(CmsRigCurveReceipt r)
    {
        var stripped = r with { CurveHashBlake2b = "", SignatureHex = "" };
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

    public static CmsRigCurveReceipt Sign(CmsRigCurveReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            CurveHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CmsRigCurveReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.CurveHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.CurveHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

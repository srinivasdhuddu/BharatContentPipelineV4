// Bharat Cinema OS - Phase C. Cinematic attention deriver.
// Pure-static. Camera-as-emotional-attention: framing tightness,
// lens focal, pacing tempo, dwell ratio, vertical intent.
// Reason-trace cinema.camera.intent. Charter fixture signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;

public static class CinematicAttentionDeriver
{
    public const string Ns = "cinema.camera.intent";

    public static CinematicAttentionReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        string shotId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrWhiteSpace(shotId)) throw new InvalidOperationException(Reason("shot-id-empty"));
        if (string.IsNullOrEmpty(request.RequestHashBlake2b)) throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b)) throw new InvalidOperationException(Reason("plan-unsigned"));

        // Each output is driven by exactly two ENS axes (auditable).
        double framing = Clamp01(tensor.Intimacy * 0.6 + tensor.Grief * 0.4);   // close-up when intimate / grieving
        double lens    = Clamp01(tensor.Awe      * 0.5 + tensor.Divinity * 0.5); // longer lens for awe
        double tempo   = Clamp01(tensor.Tension  * 0.5 + tensor.WarPressure * 0.5); // fast cuts when tense
        double dwell   = Clamp01(1.0 - tempo);
        double vertical = ClampSym1(tensor.Divinity - tensor.Grief); // push up for divinity, down for grief

        return new CinematicAttentionReceipt(
            Schema: CinematicAttentionReceipt.SchemaTag,
            JobId: request.JobId,
            ShotId: shotId,
            FramingTightness: framing,
            LensFocalNorm: lens,
            PacingTempo: tempo,
            DwellRatio: dwell,
            VerticalIntent: vertical,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourcePlanHashBlake2b: plan.PlanHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            AttentionHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(CinematicAttentionReceipt r)
    {
        var stripped = r with { AttentionHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static CinematicAttentionReceipt Sign(CinematicAttentionReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AttentionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CinematicAttentionReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.AttentionHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AttentionHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
    private static double ClampSym1(double v) => v < -1 ? -1 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

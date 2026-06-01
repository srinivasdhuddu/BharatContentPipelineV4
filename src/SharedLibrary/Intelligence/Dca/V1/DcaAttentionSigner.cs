// Bharat Cinema OS · E37 — DCA signer + curvature decision kernel.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Dca.V1;

public static class DcaAttentionSigner
{
    public const string Ns = "cinema.dca.attention";

    /// <summary>
    /// Intensity score in [-1, +1]:
    ///   I(t) = (tension+war+fear+grief)/4 − (hope+divinity)/2
    /// Higher = darker / more intense. Lower = lighter / hopeful.
    /// </summary>
    public static double Intensity(EnsEmotionalTensor t) =>
        ((t.Tension + t.WarPressure + t.Fear + t.Grief) / 4.0)
        - ((t.Hope + t.Divinity) / 2.0);

    /// <summary>
    /// Curvature magnitude: normalised L2 of per-axis delta across 8 axes.
    /// </summary>
    public static double Curvature(EnsEmotionalTensor a, EnsEmotionalTensor b)
    {
        double s =
            Sq(a.Tension - b.Tension) + Sq(a.Divinity - b.Divinity) +
            Sq(a.Grief - b.Grief) + Sq(a.Intimacy - b.Intimacy) +
            Sq(a.Awe - b.Awe) + Sq(a.Fear - b.Fear) +
            Sq(a.Hope - b.Hope) + Sq(a.WarPressure - b.WarPressure);
        return Math.Sqrt(s / 8.0);
    }

    private static double Sq(double x) => x * x;

    public static DcaAttentionReceipt Assemble(EnsEmotionalTensor fromTensor, EnsEmotionalTensor toTensor)
    {
        ArgumentNullException.ThrowIfNull(fromTensor);
        ArgumentNullException.ThrowIfNull(toTensor);
        if (string.IsNullOrWhiteSpace(fromTensor.BeatId)) throw new InvalidOperationException(Reason("from-beat-id-empty"));
        if (string.IsNullOrWhiteSpace(toTensor.BeatId)) throw new InvalidOperationException(Reason("to-beat-id-empty"));
        if (string.IsNullOrEmpty(fromTensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("from-tensor-unsigned"));
        if (string.IsNullOrEmpty(toTensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("to-tensor-unsigned"));
        if (string.Equals(fromTensor.BeatId, toTensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("from-to-same-beat"));

        var mag = Curvature(fromTensor, toTensor);
        var di = Intensity(toTensor) - Intensity(fromTensor);

        CameraActionKind action;
        if (mag >= DcaAttentionReceipt.CutMagnitudeAtOrAbove) action = CameraActionKind.Cut;
        else if (mag < DcaAttentionReceipt.DwellMagnitudeBelow) action = CameraActionKind.Dwell;
        else if (di > DcaAttentionReceipt.PushPullIntensityThreshold) action = CameraActionKind.Push;
        else if (di < -DcaAttentionReceipt.PushPullIntensityThreshold) action = CameraActionKind.Pull;
        else action = CameraActionKind.Dwell;

        return new DcaAttentionReceipt(
            Schema: DcaAttentionReceipt.SchemaTag,
            FromBeatId: fromTensor.BeatId,
            ToBeatId: toTensor.BeatId,
            ActionKind: action,
            CurvatureMagnitude: mag,
            IntensityDelta: di,
            SourceTensorFromHashBlake2b: fromTensor.TensorHashBlake2b,
            SourceTensorToHashBlake2b: toTensor.TensorHashBlake2b,
            AttentionHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(DcaAttentionReceipt r)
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

    public static DcaAttentionReceipt Sign(DcaAttentionReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(DcaAttentionReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.AttentionHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AttentionHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

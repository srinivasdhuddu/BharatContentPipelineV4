// Bharat Cinema OS · E42 — Acoustic Field Tensor (AFT).
// ENS → AcousticFieldDelta : 6-axis spatial acoustic field
// (RoomSize/ReverbDecay/EarlyReflectionDensity/SpatialWidth/
// BassExtensionHz/AirAbsorption). Distinct from cinema.acpbr.audio
// (tempo/key/mode) and cinema.esp.bgm (4-axis BGM physics) — this is
// the SPATIAL field that downstream renderers project onto loudspeaker
// arrays / binaural HRTFs. Pure-static, deterministic, RSA-signed.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Aft.V1;

public sealed record AcousticFieldDelta(
    string Schema,
    string BeatId,
    double RoomSizeMeters,
    double ReverbDecayMs,
    double EarlyReflectionDensity,
    double SpatialWidthMeters,
    double BassExtensionHz,
    double AirAbsorption,
    string SourceTensorHashBlake2b,
    string FieldHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.aft.field.v1";
}

public static class AcousticFieldTensorDeriver
{
    public const string Ns = "cinema.aft.field";

    // Bounds (locked, brother-canon):
    private const double RoomMin = 2.0,   RoomMax = 80.0;     // meters
    private const double DecayMin = 100.0, DecayMax = 6000.0; // ms (RT60-like)
    private const double WidthMin = 1.0,  WidthMax = 40.0;    // meters
    private const double BassMin = 20.0,  BassMax = 200.0;    // Hz

    public static AcousticFieldDelta Derive(
        EnsEmotionalTensor tensor,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(tensor.SignatureHex))
            throw new InvalidOperationException(Reason("tensor-unsigned-sig"));
        if (string.IsNullOrWhiteSpace(tensor.BeatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));

        // Closed-form ENS → field:
        //  RoomSize: divinity+awe expand room (cathedral), intimacy contracts (chamber)
        double roomLerp = Clamp01(0.55 * tensor.Divinity + 0.55 * tensor.Awe - 0.6 * tensor.Intimacy + 0.3);
        double roomSize = Lerp(RoomMin, RoomMax, roomLerp);

        //  ReverbDecay: same forces as room + grief stretches tail
        double decayLerp = Clamp01(0.5 * tensor.Divinity + 0.4 * tensor.Awe + 0.3 * tensor.Grief - 0.5 * tensor.Intimacy + 0.2);
        double decayMs = Lerp(DecayMin, DecayMax, decayLerp);

        //  EarlyReflectionDensity: tension/war crowd hard reflections; hope opens space
        double earlyDensity = Clamp01(0.6 * tensor.Tension + 0.5 * tensor.WarPressure - 0.3 * tensor.Hope + 0.2);

        //  SpatialWidth: awe + war pressure widen; intimacy narrows; fear collapses inward
        double widthLerp = Clamp01(0.5 * tensor.Awe + 0.4 * tensor.WarPressure - 0.6 * tensor.Intimacy - 0.4 * tensor.Fear + 0.4);
        double width = Lerp(WidthMin, WidthMax, widthLerp);

        //  BassExtension: war/fear push sub-bass down; intimacy lifts (warm small bass)
        double bassLerp = Clamp01(0.6 * tensor.WarPressure + 0.4 * tensor.Fear - 0.3 * tensor.Intimacy + 0.3);
        double bassHz = Lerp(BassMax, BassMin, bassLerp); // inverse: high pressure → LOWER Hz extension

        //  AirAbsorption: hope/intimacy = clear air (low absorption); grief/fear = muffled
        double absorption = Clamp01(0.4 * tensor.Grief + 0.3 * tensor.Fear - 0.3 * tensor.Hope - 0.2 * tensor.Intimacy + 0.3);

        var receipt = new AcousticFieldDelta(
            Schema: AcousticFieldDelta.SchemaTag,
            BeatId: tensor.BeatId,
            RoomSizeMeters: roomSize,
            ReverbDecayMs: decayMs,
            EarlyReflectionDensity: earlyDensity,
            SpatialWidthMeters: width,
            BassExtensionHz: bassHz,
            AirAbsorption: absorption,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            FieldHashBlake2b: "",
            SignatureHex: "");

        return Sign(receipt, d, n);
    }

    public static bool Verify(AcousticFieldDelta r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != AcousticFieldDelta.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.FieldHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (!InBounds(r.RoomSizeMeters, RoomMin, RoomMax)) return false;
        if (!InBounds(r.ReverbDecayMs, DecayMin, DecayMax)) return false;
        if (!InUnit(r.EarlyReflectionDensity)) return false;
        if (!InBounds(r.SpatialWidthMeters, WidthMin, WidthMax)) return false;
        if (!InBounds(r.BassExtensionHz, BassMin, BassMax)) return false;
        if (!InUnit(r.AirAbsorption)) return false;

        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.FieldHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static AcousticFieldDelta Sign(AcousticFieldDelta r, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            FieldHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(AcousticFieldDelta r)
    {
        var stripped = r with { FieldHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("beatId", stripped.BeatId);
            w.WriteString("roomSize", stripped.RoomSizeMeters.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("decayMs", stripped.ReverbDecayMs.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("earlyDensity", stripped.EarlyReflectionDensity.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("width", stripped.SpatialWidthMeters.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("bassHz", stripped.BassExtensionHz.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("absorption", stripped.AirAbsorption.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("tensorHash", stripped.SourceTensorHashBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;
    private static bool InUnit(double v) => double.IsFinite(v) && v >= 0.0 && v <= 1.0;
    private static bool InBounds(double v, double lo, double hi) => double.IsFinite(v) && v >= lo && v <= hi;
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    public static string Reason(string detail) => $"{Ns}/{detail}";
}

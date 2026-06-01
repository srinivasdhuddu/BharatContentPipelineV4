// Bharat Cinema OS - Phase D. Harmonic engine.
// Pure-static. Tensor + signed motif + signed plan -> chord
// progression + mode + key-shift + dissonance. Reason-trace
// cinema.music.harmonic.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;

public static class HarmonicEngineDeriver
{
    public const string Ns = "cinema.music.harmonic";

    public static HarmonicEngineReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        MotifEngineReceipt motif)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(motif);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b)) throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))   throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b))       throw new InvalidOperationException(Reason("plan-unsigned"));
        if (string.IsNullOrEmpty(motif.MotifHashBlake2b))     throw new InvalidOperationException(Reason("motif-unsigned"));

        (string mode, string prog) = PickModeAndProgression(tensor);
        int keyShift = ClampInt(
            (int)Math.Round((tensor.Divinity - tensor.Grief) * 5.0, MidpointRounding.AwayFromZero),
            -5, 5);
        double dissonance = Clamp01(tensor.Tension * 0.5 + tensor.WarPressure * 0.5);

        return new HarmonicEngineReceipt(
            Schema: HarmonicEngineReceipt.SchemaTag,
            JobId: request.JobId,
            ModeName: mode,
            ChordProgressionCsv: prog,
            KeyShiftSemitones: keyShift,
            Dissonance: dissonance,
            SourceMotifHashBlake2b: motif.MotifHashBlake2b,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourcePlanHashBlake2b: plan.PlanHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            HarmonicHashBlake2b: "",
            SignatureHex: "");
    }

    private static (string mode, string progression) PickModeAndProgression(EnsEmotionalTensor t)
    {
        // Dominant emotion picks the harmonic colour. Tie-break order fixed
        // for determinism: divinity, grief, fear, war.
        double divinity = t.Divinity, grief = t.Grief, fear = t.Fear, war = t.WarPressure;
        double best = divinity; string mode = "major";    string prog = "I-IV-V-I";
        if (grief > best) { best = grief; mode = "minor";       prog = "i-VI-III-VII"; }
        if (fear  > best) { best = fear;  mode = "phrygian";    prog = "i-bII-V-i"; }
        if (war   > best) { best = war;   mode = "locrian";     prog = "i-bV-V-i"; }
        if (best <= 0.5) { mode = "dorian"; prog = "i-IV-i-VII"; }
        return (mode, prog);
    }

    private static byte[] CanonicalJson(HarmonicEngineReceipt r)
    {
        var stripped = r with { HarmonicHashBlake2b = "", SignatureHex = "" };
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

    public static HarmonicEngineReceipt Sign(HarmonicEngineReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            HarmonicHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(HarmonicEngineReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.HarmonicHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.HarmonicHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
    private static int ClampInt(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

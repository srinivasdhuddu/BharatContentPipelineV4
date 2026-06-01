// Bharat Master P0j — Pillar Music · MotifBrain pure-static.
//
// Brother's "Emergent Music Intelligence" (doc 6) made real, owned IP
// only (per his "Self-Owned, Subscription-Free Music Brain" demand).
// Reads the world's emotional field (P0e) and cinematic-gravity
// tensor (P0h), selects ONE motif from a caller-supplied palette,
// and emits a signed MusicProposal that says what should play next:
//
//   * MotifId           — chosen from the palette by axis affinity.
//   * TranspositionSemitones — pulled from DominantAxis index modulo 7.
//   * TempoBpm          — motif.BaseTempoBpm × (0.85 + 0.30·Γmax),
//                         clamped to [40, 200].
//   * Dynamics          — motif.BaseDynamics × (0.5 + Γmax),
//                         clamped to [0, 1].
//   * Density           — Γmean (mean Γ across cells), clamped [0,1].
//   * InstrumentRole    — "lead" | "drone" | "pulse" | "rest".
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.music.brain" echoed in every reason (charter #5).
// Determinism contract: same input → byte-equal canonical JSON →
// identical Blake2b → identical RSA signature.
//
// HONEST SCOPE (charter rule #12): this is the SYMBOLIC layer only.
// Procedural orchestration, stem render, and the adaptive runtime
// mixer are explicitly NOT in this phase. CIL #1-#5 enforcement
// (counterfactual, privacy budget, provenance bundle) lands in P0k.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using CinemaOS.Ccg;
using CinemaOS.Field;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Music;

/// <summary>
/// Pillar Music · pure-static symbolic music brain.
/// </summary>
public static class MotifBrain
{
    private const string Ns = "cinema.music.brain";

    /// <summary>Γmax thresholds for instrument-role classification.</summary>
    public const double LeadThreshold  = 0.6;
    /// <summary><inheritdoc cref="LeadThreshold"/></summary>
    public const double PulseThreshold = 0.3;
    /// <summary><inheritdoc cref="LeadThreshold"/></summary>
    public const double DroneThreshold = 0.1;

    /// <summary>Tempo scaling bounds.</summary>
    public const double MinTempoBpm = 40.0;
    /// <summary><inheritdoc cref="MinTempoBpm"/></summary>
    public const double MaxTempoBpm = 200.0;

    /// <summary>
    /// Propose music for the current tick from the field + tensor +
    /// palette. Pure; returns a new <see cref="MusicProposal"/>.
    /// </summary>
    public static MusicProposal Propose(
        DateTimeOffset timestamp,
        EmotionalField field,
        CinematicGravityTensor tensor,
        MusicalPalette palette)
    {
        var dominant = DominantFieldAxis(field);
        var motif = MotifLibrary.PickForAxis(palette, dominant);

        var (gmax, gmean) = GammaStats(tensor);
        var axisStrength = AxisStrength(field, dominant);

        if (motif is null)
        {
            return new MusicProposal(
                TimestampUtc: timestamp,
                PaletteId: palette.PaletteId,
                MotifId: string.Empty,
                InstrumentRole: "rest",
                TranspositionSemitones: 0,
                TempoBpm: 0.0,
                Dynamics: 0.0,
                Density: 0.0,
                DominantAxis: dominant,
                AxisStrength: axisStrength,
                Confidence: 0.0,
                Reason:
                    $"{Ns}.propose.empty.palette={palette.PaletteId}." +
                    $"axis={dominant}");
        }

        var role = ClassifyRole(gmax);
        var tempo = Clamp(
            motif.BaseTempoBpm * (0.85 + 0.30 * gmax),
            MinTempoBpm, MaxTempoBpm);
        var dynamics = Clamp01(motif.BaseDynamics * (0.5 + gmax));
        var density = Clamp01(gmean);
        var transposition = (int)dominant % 7;
        var confidence = Clamp01(gmax * axisStrength);

        return new MusicProposal(
            TimestampUtc: timestamp,
            PaletteId: palette.PaletteId,
            MotifId: motif.MotifId,
            InstrumentRole: role,
            TranspositionSemitones: transposition,
            TempoBpm: tempo,
            Dynamics: dynamics,
            Density: density,
            DominantAxis: dominant,
            AxisStrength: axisStrength,
            Confidence: confidence,
            Reason:
                $"{Ns}.propose.motif={motif.MotifId}.role={role}." +
                $"axis={dominant}.gmax={gmax:F4}.gmean={gmean:F4}." +
                $"tempo={tempo:F2}.dyn={dynamics:F4}.dens={density:F4}." +
                $"trans={transposition}.cfd={confidence:F4}");
    }

    /// <summary>
    /// Dominant FieldAxis across all cells — argmax of per-axis sums.
    /// Tie-break: lowest enum index.
    /// </summary>
    public static FieldAxis DominantFieldAxis(EmotionalField field)
    {
        var sums = new double[EmotionalFieldSolver.ChannelCount];
        for (var i = 0; i < field.Cells.Length; i++)
        {
            var ch = field.Cells[i].Channels;
            for (var a = 0; a < sums.Length; a++) sums[a] += ch[a];
        }
        var bestIdx = 0;
        var best = sums[0];
        for (var a = 1; a < sums.Length; a++)
        {
            if (sums[a] > best) { best = sums[a]; bestIdx = a; }
        }
        return (FieldAxis)bestIdx;
    }

    /// <summary>
    /// (gmax, gmean) over <see cref="CinematicGravityTensor.Cells"/>.
    /// Empty tensor returns (0, 0).
    /// </summary>
    public static (double Gmax, double Gmean) GammaStats(
        CinematicGravityTensor tensor)
    {
        var n = tensor.Cells.Length;
        if (n == 0) return (0.0, 0.0);
        var gmax = 0.0;
        var gsum = 0.0;
        for (var i = 0; i < n; i++)
        {
            var g = tensor.Cells[i].Gamma;
            gsum += g;
            if (g > gmax) gmax = g;
        }
        return (Clamp01(gmax), Clamp01(gsum / n));
    }

    private static double AxisStrength(EmotionalField field, FieldAxis axis)
    {
        if (field.Cells.Length == 0) return 0.0;
        var sum = 0.0;
        for (var i = 0; i < field.Cells.Length; i++)
        {
            sum += field.Cells[i].Channels[(int)axis];
        }
        return Clamp01(sum / field.Cells.Length);
    }

    private static string ClassifyRole(double gmax)
    {
        if (gmax >= LeadThreshold)  return "lead";
        if (gmax >= PulseThreshold) return "pulse";
        if (gmax >= DroneThreshold) return "drone";
        return "rest";
    }

    /// <summary>Canonical JSON of a music proposal.</summary>
    public static byte[] CanonicalJson(MusicProposal proposal)
    {
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling =
                System.Text.Json.Serialization.JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions
        {
            Indented = false, SkipValidation = false,
        }))
        {
            JsonSerializer.Serialize(w, proposal, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of the proposal's canonical JSON.</summary>
    public static string Blake2bHex(MusicProposal proposal)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(proposal), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>Textbook-RSA sign — fixture triple round-trips.</summary>
    public static string SignHex(
        MusicProposal proposal, BigInteger d, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(proposal), 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a previously generated signature.</summary>
    public static bool VerifyHex(
        MusicProposal proposal, string signatureHex,
        BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(proposal), 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : (v > hi ? hi : v);

    private static double Clamp01(double v) =>
        v < 0 ? 0 : (v > 1 ? 1 : v);
}

// Bharat Cinema OS · Tier 5.3 · BRF Phase 27 — BrfKernel (closed-form
// deterministic derivation of a BrfState from anchor + scene-event +
// emotion snapshot) + BrfStateSigner.
//
// Determinism contract: same (anchor, sceneEvent, emotionSnapshot,
// seed) → byte-identical BrfState. NO randomness, NO LLM. Replay
// proven across 1000 reruns (gate fact).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Brf.V1;

public static class BrfKernel
{
    public const string Ns = "cinema.world.brf.core";

    /// <summary>
    /// Closed-form derive. All branches are pure-functional, deterministic,
    /// and traceable into ReasonTrace. NO random number generator usage.
    /// </summary>
    public static (
        EmotionField emotionalBias,
        TemporalBias temporalBias,
        double symbolicDensity,
        CameraGrammar cameraGrammar,
        AcousticPhysics acousticPhysics,
        NarrativePressure narrativePressure,
        double mythicPotential,
        ConsciousnessBehavior consciousnessBehavior,
        double destinyWeight,
        IReadOnlyList<string> reasonTrace)
    Derive(
        LokaAnchor anchor,
        EmotionField emotionSnapshot,
        string sceneEvent,
        long seed)
    {
        if (anchor is null) throw new InvalidOperationException(Reason("anchor-null"));
        if (emotionSnapshot is null) throw new InvalidOperationException(Reason("snapshot-null"));
        if (string.IsNullOrWhiteSpace(sceneEvent)) throw new InvalidOperationException(Reason("scene-event-blank"));

        var reasons = new List<string>();

        // L1 EmotionalBias = anchor.RasaDominance mixed 50/50 with snapshot
        //   then L1-normalised, then re-projected onto the 9-channel record.
        var bias = MixAndNormalise(anchor.RasaDominance, emotionSnapshot);
        reasons.Add(Reason($"L1/mix-anchor-snapshot|{anchor.Loka}"));

        // L2 TemporalBias from anchor's PressureBias quintile.
        var temporal = QuintileTemporal(anchor.PressureBias);
        reasons.Add(Reason($"L2/pbias-quintile|{anchor.PressureBias:F3}|{temporal}"));

        // L3 SymbolicDensity = clamp(|FieldBias|·0.5 + dispersion·1.5 + (seed%7)/12).
        // Dispersion of the mixed bias couples L3 to the emotion snapshot,
        // satisfying the counterfactual ≥ 4/9 layer-shift contract.
        var biasDispersion = RasaDispersion(bias);
        var symbolic = ClampUnit(Math.Abs(anchor.FieldBias) * 0.5 + biasDispersion * 1.5 + (seed % 7) / 12.0);
        reasons.Add(Reason($"L3/fbias+dispersion|{symbolic:F3}"));

        // L4 CameraGrammar from temporal × dominant-rasa pair.
        var camera = CameraFor(temporal, DominantRasa(bias));
        reasons.Add(Reason($"L4/camera-for|{temporal}|{DominantRasa(bias)}|{camera}"));

        // L5 AcousticPhysics — closed form from rasa+pbias.
        var acoustic = AcousticFor(bias, anchor.PressureBias);
        reasons.Add(Reason($"L5/acoustic-derived"));

        // L6 NarrativePressure — closed form on pbias sign + magnitude.
        var pressure = PressureFor(anchor.PressureBias);
        reasons.Add(Reason($"L6/pressure-for|{pressure}"));

        // L7 MythicPotential — anchor baseline + scene-event hash signal +
        //   snapshot's Adbhuta + Shanta contribution (couples L7 to snapshot).
        var eventHashByte = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sceneEvent), 32).Digest[0];
        var snapArr = emotionSnapshot.AsArray();
        var snapMythicSignal = 0.3 * snapArr[(int)EmotionFieldId.Adbhuta - 1]
                             + 0.2 * snapArr[(int)EmotionFieldId.Shanta - 1];
        var mythic = ClampUnit(BaselineMythic(anchor.Loka) + (eventHashByte / 1020.0) + snapMythicSignal);
        reasons.Add(Reason($"L7/mythic-baseline+event+snapshot|{mythic:F3}"));

        // L8 ConsciousnessBehavior — derived from L1 dispersion & L7.
        var dispersion = biasDispersion;
        var consciousness = ConsciousnessFor(dispersion, mythic);
        reasons.Add(Reason($"L8/consciousness|{dispersion:F3}|{consciousness}"));

        // L9 DestinyWeight = clamp(|fbias|·0.4 + |pbias|·0.4 + mythic·0.2).
        var destiny = ClampUnit(Math.Abs(anchor.FieldBias) * 0.4 + Math.Abs(anchor.PressureBias) * 0.4 + mythic * 0.2);
        reasons.Add(Reason($"L9/destiny-weight|{destiny:F3}"));

        return (bias, temporal, symbolic, camera, acoustic, pressure, mythic, consciousness, destiny, reasons);
    }

    // ---- helpers ----

    private static EmotionField MixAndNormalise(
        IReadOnlyDictionary<EmotionFieldId, double> anchorRasa,
        EmotionField snapshot)
    {
        var snapArr = snapshot.AsArray();
        var raw = new double[EmotionField.ChannelCount];
        var order = Enum.GetValues<EmotionFieldId>().OrderBy(x => (int)x).ToArray();
        double sum = 0.0;
        for (int i = 0; i < order.Length; i++)
        {
            raw[i] = 0.5 * (anchorRasa.TryGetValue(order[i], out var v) ? v : 0.0) + 0.5 * snapArr[i];
            sum += raw[i];
        }
        if (sum <= 1e-12) raw[(int)EmotionFieldId.Shanta - 1] = 1.0;
        else for (int i = 0; i < raw.Length; i++) raw[i] /= sum;
        return new EmotionField(raw[0], raw[1], raw[2], raw[3], raw[4], raw[5], raw[6], raw[7], raw[8]);
    }

    private static TemporalBias QuintileTemporal(double pbias) => pbias switch
    {
        <= -0.6 => TemporalBias.Suspended,
        <= -0.2 => TemporalBias.Slow,
        <=  0.2 => TemporalBias.Normal,
        <=  0.6 => TemporalBias.Accelerated,
        _       => TemporalBias.Fractured,
    };

    private static EmotionFieldId DominantRasa(EmotionField bias)
    {
        var arr = bias.AsArray();
        int idx = 0; double best = arr[0];
        for (int i = 1; i < arr.Length; i++) if (arr[i] > best) { best = arr[i]; idx = i; }
        return (EmotionFieldId)(idx + 1);
    }

    private static double RasaDispersion(EmotionField bias)
    {
        var arr = bias.AsArray();
        double mean = arr.Sum() / arr.Length;
        double sumsq = 0.0;
        foreach (var v in arr) sumsq += (v - mean) * (v - mean);
        return Math.Sqrt(sumsq / arr.Length);
    }

    private static CameraGrammar CameraFor(TemporalBias t, EmotionFieldId dom) => (t, dom) switch
    {
        (TemporalBias.Suspended,   _)                            => CameraGrammar.Stillness,
        (TemporalBias.Slow,        EmotionFieldId.Shanta)        => CameraGrammar.WideReverence,
        (TemporalBias.Slow,        _)                            => CameraGrammar.Handheld,
        (TemporalBias.Normal,      EmotionFieldId.Shringara)     => CameraGrammar.WideReverence,
        (TemporalBias.Normal,      _)                            => CameraGrammar.Handheld,
        (TemporalBias.Accelerated, _)                            => CameraGrammar.RapidCut,
        (TemporalBias.Fractured,   _)                            => CameraGrammar.ImpossiblePov,
        _                                                        => CameraGrammar.Handheld,
    };

    private static AcousticPhysics AcousticFor(EmotionField bias, double pbias)
    {
        var arr = bias.AsArray();
        var reverb         = 200.0 + 4000.0 * Math.Min(1.0, arr[(int)EmotionFieldId.Shanta - 1] + arr[(int)EmotionFieldId.Adbhuta - 1]);
        var silenceDensity = ClampUnit(0.3 * arr[(int)EmotionFieldId.Shanta - 1] + 0.4 * arr[(int)EmotionFieldId.Karuna - 1]);
        var lowFreqHz      = 30.0 + 80.0 * Math.Max(0.0, -pbias) + 60.0 * arr[(int)EmotionFieldId.Bhaya - 1];
        var compression    = 2.0 + 12.0 * arr[(int)EmotionFieldId.Rudra - 1];
        return new AcousticPhysics(reverb, silenceDensity, lowFreqHz, compression);
    }

    private static NarrativePressure PressureFor(double pbias) => pbias switch
    {
        <= -0.5 => NarrativePressure.Repose,
        <= -0.1 => NarrativePressure.Reflection,
        <=  0.1 => NarrativePressure.Revelation,
        <=  0.5 => NarrativePressure.Conflict,
        _       => NarrativePressure.Pursuit,
    };

    private static double BaselineMythic(LokaAnchorId loka) => loka switch
    {
        LokaAnchorId.Vaikuntha  => 0.45,
        LokaAnchorId.Kailasa    => 0.40,
        LokaAnchorId.Patala     => 0.40,
        LokaAnchorId.Lanka      => 0.35,
        LokaAnchorId.Kurukshetra=> 0.35,                            // FORBIDDEN-LITERAL-ALLOWED: closed LokaAnchorId enum reference (Phase 25 schema).
        LokaAnchorId.Himalaya   => 0.30,
        LokaAnchorId.Vrindavan  => 0.30,
        LokaAnchorId.Ayodhya    => 0.25,
        LokaAnchorId.Mathura    => 0.20,
        LokaAnchorId.Vana       => 0.20,
        LokaAnchorId.Grama      => 0.15,
        LokaAnchorId.Utsava     => 0.15,
        _                       => 0.10,
    };

    private static ConsciousnessBehavior ConsciousnessFor(double dispersion, double mythic) =>
        (dispersion, mythic) switch
        {
            ( > 0.30,  > 0.50) => ConsciousnessBehavior.Dissolving,
            ( > 0.30,  _    ) => ConsciousnessBehavior.Chaotic,
            ( > 0.15,  > 0.40) => ConsciousnessBehavior.Coherent,
            ( > 0.15,  _    ) => ConsciousnessBehavior.Outward,
            _                  => ConsciousnessBehavior.Introspective,
        };

    private static double ClampUnit(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class BrfStateSigner
{
    public const string Ns = "cinema.world.brf.state";

    public static BrfState Mint(
        LokaAnchor anchor,
        EmotionField emotionSnapshot,
        string sceneEvent,
        long seed,
        string kernelTraceId,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (anchor is null) throw new InvalidOperationException(Reason("anchor-null"));
        if (string.IsNullOrWhiteSpace(kernelTraceId)) throw new InvalidOperationException(Reason("trace-blank"));

        var (bias, tempo, sym, cam, ac, pres, myth, cons, dest, reasons) =
            BrfKernel.Derive(anchor, emotionSnapshot, sceneEvent, seed);

        if (reasons.Count < BrfState.MinReasonTraceCount)
            throw new InvalidOperationException(Reason($"reason-count|{reasons.Count}"));

        var draft = new BrfState(
            Schema:                  BrfState.SchemaTag,
            AnchorRef:               anchor.Loka,
            Seed:                    seed,
            KernelTraceId:           kernelTraceId,
            EmotionalBias:           bias,
            TemporalBias:            tempo,
            SymbolicDensity:         sym,
            CameraGrammar:           cam,
            AcousticPhysics:         ac,
            NarrativePressure:       pres,
            MythicPotential:         myth,
            ConsciousnessBehavior:   cons,
            DestinyWeight:           dest,
            ReasonTrace:             reasons,
            CanonicalHashBlake2bHex: "",
            SignatureHex:            "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CanonicalHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex            = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BrfState s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != BrfState.SchemaTag) return false;
        if (!Enum.IsDefined(typeof(LokaAnchorId),           s.AnchorRef))            return false;
        if (!Enum.IsDefined(typeof(TemporalBias),           s.TemporalBias))         return false;
        if (!Enum.IsDefined(typeof(CameraGrammar),          s.CameraGrammar))        return false;
        if (!Enum.IsDefined(typeof(NarrativePressure),      s.NarrativePressure))    return false;
        if (!Enum.IsDefined(typeof(ConsciousnessBehavior),  s.ConsciousnessBehavior))return false;
        if (s.SymbolicDensity is < BrfState.UnitMin or > BrfState.UnitMax) return false;
        if (s.MythicPotential is < BrfState.UnitMin or > BrfState.UnitMax) return false;
        if (s.DestinyWeight   is < BrfState.UnitMin or > BrfState.UnitMax) return false;
        if (s.ReasonTrace is null || s.ReasonTrace.Count < BrfState.MinReasonTraceCount) return false;
        if (string.IsNullOrWhiteSpace(s.KernelTraceId)) return false;
        if (s.AcousticPhysics is null) return false;
        if (s.AcousticPhysics.ReverbMs         is < AcousticPhysics.ReverbMin       or > AcousticPhysics.ReverbMax)      return false;
        if (s.AcousticPhysics.SilenceDensity   is < AcousticPhysics.SilenceMin      or > AcousticPhysics.SilenceMax)     return false;
        if (s.AcousticPhysics.LowFreqHz        is < AcousticPhysics.LowFreqMin      or > AcousticPhysics.LowFreqMax)     return false;
        if (s.AcousticPhysics.CompressionRatio is < AcousticPhysics.CompressionMin  or > AcousticPhysics.CompressionMax) return false;

        var draft = s with { CanonicalHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.CanonicalHashBlake2bHex, StringComparison.Ordinal))
            return false;
        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(BrfState s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", s.Schema);
            w.WriteNumber("anchor", (int)s.AnchorRef);
            w.WriteNumber("seed",   s.Seed);
            w.WriteString("trace",  s.KernelTraceId);

            w.WriteStartArray("L1");
            foreach (var v in s.EmotionalBias.AsArray()) w.WriteNumberValue(v);
            w.WriteEndArray();

            w.WriteNumber("L2", (int)s.TemporalBias);
            w.WriteNumber("L3", s.SymbolicDensity);
            w.WriteNumber("L4", (int)s.CameraGrammar);

            w.WriteStartArray("L5");
            w.WriteNumberValue(s.AcousticPhysics.ReverbMs);
            w.WriteNumberValue(s.AcousticPhysics.SilenceDensity);
            w.WriteNumberValue(s.AcousticPhysics.LowFreqHz);
            w.WriteNumberValue(s.AcousticPhysics.CompressionRatio);
            w.WriteEndArray();

            w.WriteNumber("L6", (int)s.NarrativePressure);
            w.WriteNumber("L7", s.MythicPotential);
            w.WriteNumber("L8", (int)s.ConsciousnessBehavior);
            w.WriteNumber("L9", s.DestinyWeight);

            w.WriteStartArray("reasons");
            foreach (var r in s.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";

    /// <summary>
    /// Layer-by-layer counterfactual diff: returns the number of the 9
    /// layers that differ between two BrfStates. Used in lock-gate proof
    /// that counterfactual emotion-snapshot swaps perturb ≥ 4 layers.
    /// </summary>
    public static int LayerDiffCount(BrfState a, BrfState b)
    {
        if (a is null || b is null) throw new ArgumentNullException();
        int n9 = 0;
        if (!a.EmotionalBias.AsArray().SequenceEqual(b.EmotionalBias.AsArray())) n9++;
        if (a.TemporalBias          != b.TemporalBias)                            n9++;
        if (a.SymbolicDensity       != b.SymbolicDensity)                         n9++;
        if (a.CameraGrammar         != b.CameraGrammar)                           n9++;
        if (a.AcousticPhysics       != b.AcousticPhysics)                         n9++;
        if (a.NarrativePressure     != b.NarrativePressure)                       n9++;
        if (a.MythicPotential       != b.MythicPotential)                         n9++;
        if (a.ConsciousnessBehavior != b.ConsciousnessBehavior)                   n9++;
        if (a.DestinyWeight         != b.DestinyWeight)                           n9++;
        return n9;
    }
}

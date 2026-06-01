// Bharat Cinema OS · Tier 5.4 · BRF Phase 28 — Triple Projection
// engine + signers. Three pure-static closed-form variants applied to
// the same BrfState; pairwise distinct on \u2265 4 layers (gate-proved).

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

public static class BrfProjectionMatrixSigner
{
    public const string Ns = "cinema.world.brf.projection.matrix";

    public static BrfProjectionMatrix Mint(
        BrfProjectionKind kind,
        string parameterFingerprint,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (!Enum.IsDefined(typeof(BrfProjectionKind), kind))
            throw new InvalidOperationException(Reason($"kind-undef|{kind}"));
        if (string.IsNullOrWhiteSpace(parameterFingerprint))
            throw new InvalidOperationException(Reason("param-blank"));

        var fingerprintHash = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(parameterFingerprint), 32).Digest);

        var draft = new BrfProjectionMatrix(
            Schema:                         BrfProjectionMatrix.SchemaTag,
            Kind:                           kind,
            Ordinal:                        (int)kind,
            ParameterFingerprintBlake2bHex: fingerprintHash,
            SignatureHex:                   "");
        var msg = new BigInteger(Blake2bHash.Hash(CanonicalJson(draft), 32).Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return draft with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(BrfProjectionMatrix m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (m.Schema != BrfProjectionMatrix.SchemaTag) return false;
        if (!Enum.IsDefined(typeof(BrfProjectionKind), m.Kind)) return false;
        if (m.Ordinal != (int)m.Kind) return false;
        if (string.IsNullOrWhiteSpace(m.ParameterFingerprintBlake2bHex) ||
            m.ParameterFingerprintBlake2bHex.Length != BrfProjectionMatrix.HashHexBytes) return false;
        var draft = m with { SignatureHex = "" };
        var msg = new BigInteger(Blake2bHash.Hash(CanonicalJson(draft), 32).Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse(m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] CanonicalJson(BrfProjectionMatrix m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", m.Schema);
            w.WriteNumber("kind",   (int)m.Kind);
            w.WriteString("fp",     m.ParameterFingerprintBlake2bHex);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class BrfProjector
{
    public const string Ns = "cinema.world.brf.projection";

    /// <summary>
    /// Apply the projection matrix to the source BrfState. Deterministic,
    /// closed-form, no LLM, no randomness. Returns a signed projection
    /// pointing back at the source-state hash.
    /// </summary>
    public static BrfProjection Apply(
        BrfState state,
        BrfProjectionMatrix matrix,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (state is null)  throw new InvalidOperationException(Reason("state-null"));
        if (matrix is null) throw new InvalidOperationException(Reason("matrix-null"));

        var reasons = new List<string>();
        var bias    = state.EmotionalBias;
        var temp    = state.TemporalBias;
        var sym     = state.SymbolicDensity;
        var cam     = state.CameraGrammar;
        var ac      = state.AcousticPhysics;
        var pres    = state.NarrativePressure;
        var myth    = state.MythicPotential;
        var cons    = state.ConsciousnessBehavior;
        var dest    = state.DestinyWeight;

        switch (matrix.Kind)
        {
            case BrfProjectionKind.CharacterMirror:
                // Mirror: amplify Shringara / Karuna, dampen Rudra / Bhaya,
                //         force WideReverence camera, Reflection pressure,
                //         shift consciousness to Introspective.
                bias = BlendRasa(bias, EmotionFieldId.Shringara, +0.20)
                          .pipe(b => BlendRasa(b, EmotionFieldId.Karuna,    +0.15))
                          .pipe(b => BlendRasa(b, EmotionFieldId.Rudra,     -0.20))
                          .pipe(b => BlendRasa(b, EmotionFieldId.Bhaya,     -0.15))
                          .pipe(Renormalise);
                cam  = CameraGrammar.WideReverence;
                pres = NarrativePressure.Reflection;
                cons = ConsciousnessBehavior.Introspective;
                sym  = Clamp01(sym * 1.10);
                myth = Clamp01(myth * 1.15);
                ac   = ac with { ReverbMs = Math.Min(AcousticPhysics.ReverbMax, ac.ReverbMs * 1.25) };
                reasons.Add($"{Ns}/mirror/amplify-shringara-karuna");
                reasons.Add($"{Ns}/mirror/dampen-rudra-bhaya");
                reasons.Add($"{Ns}/mirror/widereverence-reflection-introspective");
                break;

            case BrfProjectionKind.AntagonistPressure:
                // Antagonist: amplify Rudra / Bhaya / Bibhatsa, accelerate
                //             temporal, RapidCut camera, Conflict pressure,
                //             consciousness \u2192 Chaotic.
                bias = BlendRasa(bias, EmotionFieldId.Rudra,    +0.25)
                          .pipe(b => BlendRasa(b, EmotionFieldId.Bhaya,    +0.15))
                          .pipe(b => BlendRasa(b, EmotionFieldId.Bibhatsa, +0.10))
                          .pipe(b => BlendRasa(b, EmotionFieldId.Shanta,   -0.20))
                          .pipe(Renormalise);
                temp = temp == TemporalBias.Suspended ? TemporalBias.Accelerated
                      : temp == TemporalBias.Slow      ? TemporalBias.Normal
                      : temp == TemporalBias.Normal    ? TemporalBias.Accelerated
                      :                                  TemporalBias.Fractured;
                cam  = CameraGrammar.RapidCut;
                pres = NarrativePressure.Conflict;
                cons = ConsciousnessBehavior.Chaotic;
                sym  = Clamp01(sym * 0.90);
                ac   = ac with
                {
                    CompressionRatio = Math.Min(AcousticPhysics.CompressionMax, ac.CompressionRatio * 1.40),
                    LowFreqHz        = Math.Min(AcousticPhysics.LowFreqMax,     ac.LowFreqHz        * 1.30),
                };
                dest = Clamp01(dest * 1.20);
                reasons.Add($"{Ns}/antagonist/amplify-rudra-bhaya-bibhatsa");
                reasons.Add($"{Ns}/antagonist/temporal-accelerate-or-fracture");
                reasons.Add($"{Ns}/antagonist/rapidcut-conflict-chaotic");
                break;

            case BrfProjectionKind.AudienceBody:
                // Audience-body: tune shot-pace \u00d7 silence-density \u00d7 low-freq
                // bed to act on viewer physiology; couple Adbhuta / Shringara.
                bias = BlendRasa(bias, EmotionFieldId.Adbhuta,   +0.15)
                          .pipe(b => BlendRasa(b, EmotionFieldId.Shringara, +0.10))
                          .pipe(Renormalise);
                temp = temp == TemporalBias.Fractured ? TemporalBias.Accelerated
                      : temp == TemporalBias.Suspended ? TemporalBias.Slow
                      :                                  temp;
                cam  = cam == CameraGrammar.ImpossiblePov ? CameraGrammar.RapidCut : cam;
                pres = pres == NarrativePressure.Pursuit ? NarrativePressure.Revelation : pres;
                cons = cons == ConsciousnessBehavior.Chaotic ? ConsciousnessBehavior.Outward : cons;
                sym  = Clamp01(sym + 0.05);
                myth = Clamp01(myth + 0.10);
                dest = Clamp01(dest + 0.05);
                ac   = ac with
                {
                    SilenceDensity = Clamp01(ac.SilenceDensity + 0.10),
                    LowFreqHz      = Math.Min(AcousticPhysics.LowFreqMax, ac.LowFreqHz + 12.0),
                    ReverbMs       = Math.Min(AcousticPhysics.ReverbMax,  ac.ReverbMs  + 200.0),
                };
                reasons.Add($"{Ns}/audience/amplify-adbhuta-shringara");
                reasons.Add($"{Ns}/audience/silence+lowfreq+reverb-coupling");
                reasons.Add($"{Ns}/audience/tame-fracture-suspended-impossible");
                break;

            default:
                throw new InvalidOperationException($"{Ns}/kind-unhandled|{matrix.Kind}");
        }

        var draft = new BrfProjection(
            Schema:                         BrfProjection.SchemaTag,
            Kind:                           matrix.Kind,
            SourceBrfStateHashBlake2bHex:   state.CanonicalHashBlake2bHex,
            ProjectionMatrixHashBlake2bHex: matrix.ParameterFingerprintBlake2bHex,
            EmotionalBias:                  bias,
            TemporalBias:                   temp,
            SymbolicDensity:                sym,
            CameraGrammar:                  cam,
            AcousticPhysics:                ac,
            NarrativePressure:              pres,
            MythicPotential:                myth,
            ConsciousnessBehavior:          cons,
            DestinyWeight:                  dest,
            ReasonTrace:                    reasons,
            CanonicalHashBlake2bHex:        "",
            SignatureHex:                   "");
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

    public static bool Verify(BrfProjection p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != BrfProjection.SchemaTag) return false;
        if (!Enum.IsDefined(typeof(BrfProjectionKind), p.Kind)) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < BrfProjection.MinReasonTraceCount) return false;
        if (p.AcousticPhysics is null) return false;
        var draft = p with { CanonicalHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.CanonicalHashBlake2bHex, StringComparison.Ordinal))
            return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    public static int LayerDiffCount(BrfProjection a, BrfProjection b)
    {
        if (a is null || b is null) throw new ArgumentNullException();
        int n9 = 0;
        if (!a.EmotionalBias.AsArray().SequenceEqual(b.EmotionalBias.AsArray())) n9++;
        if (a.TemporalBias          != b.TemporalBias)          n9++;
        if (a.SymbolicDensity       != b.SymbolicDensity)       n9++;
        if (a.CameraGrammar         != b.CameraGrammar)         n9++;
        if (a.AcousticPhysics       != b.AcousticPhysics)       n9++;
        if (a.NarrativePressure     != b.NarrativePressure)     n9++;
        if (a.MythicPotential       != b.MythicPotential)       n9++;
        if (a.ConsciousnessBehavior != b.ConsciousnessBehavior) n9++;
        if (a.DestinyWeight         != b.DestinyWeight)         n9++;
        return n9;
    }

    // ---- helpers ----

    private static EmotionField BlendRasa(EmotionField f, EmotionFieldId k, double delta)
    {
        var arr = f.AsArray();
        arr[(int)k - 1] = Math.Max(0.0, Math.Min(1.0, arr[(int)k - 1] + delta));
        return new EmotionField(arr[0], arr[1], arr[2], arr[3], arr[4], arr[5], arr[6], arr[7], arr[8]);
    }

    private static EmotionField Renormalise(EmotionField f)
    {
        var arr = f.AsArray();
        double sum = arr.Sum();
        if (sum <= 1e-12) { arr[(int)EmotionFieldId.Shanta - 1] = 1.0; return new EmotionField(arr[0], arr[1], arr[2], arr[3], arr[4], arr[5], arr[6], arr[7], arr[8]); }
        for (int i = 0; i < arr.Length; i++) arr[i] /= sum;
        return new EmotionField(arr[0], arr[1], arr[2], arr[3], arr[4], arr[5], arr[6], arr[7], arr[8]);
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    private static byte[] CanonicalJson(BrfProjection p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  p.Schema);
            w.WriteNumber("kind",    (int)p.Kind);
            w.WriteString("src",     p.SourceBrfStateHashBlake2bHex);
            w.WriteString("matfp",   p.ProjectionMatrixHashBlake2bHex);
            w.WriteStartArray("L1"); foreach (var v in p.EmotionalBias.AsArray()) w.WriteNumberValue(v); w.WriteEndArray();
            w.WriteNumber("L2", (int)p.TemporalBias);
            w.WriteNumber("L3", p.SymbolicDensity);
            w.WriteNumber("L4", (int)p.CameraGrammar);
            w.WriteStartArray("L5");
            w.WriteNumberValue(p.AcousticPhysics.ReverbMs);
            w.WriteNumberValue(p.AcousticPhysics.SilenceDensity);
            w.WriteNumberValue(p.AcousticPhysics.LowFreqHz);
            w.WriteNumberValue(p.AcousticPhysics.CompressionRatio);
            w.WriteEndArray();
            w.WriteNumber("L6", (int)p.NarrativePressure);
            w.WriteNumber("L7", p.MythicPotential);
            w.WriteNumber("L8", (int)p.ConsciousnessBehavior);
            w.WriteNumber("L9", p.DestinyWeight);
            w.WriteStartArray("reasons"); foreach (var r in p.ReasonTrace) w.WriteStringValue(r); w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

internal static class FluentExt
{
    public static T pipe<T>(this T v, Func<T, T> f) => f(v);
}
